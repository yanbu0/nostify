# Nostify Class Specification

## Overview

`Nostify` is the default implementation of `INostify`. It provides the core event-sourcing functionality including event persistence to Cosmos DB, event publishing to Kafka, aggregate rehydration, and projection management.

## Class Definition

```csharp
public class Nostify : INostify, IDisposable
```

## Constructor

The primary public constructor is for development (no Kafka credentials):

```csharp
public Nostify(
    string primaryKey,
    string dbName,
    string cosmosEndpointUri,
    string kafkaUrl,
    IHttpClientFactory httpClientFactory,
    string defaultPartitionKeyPath = "/tenantId",
    Guid defaultTenantId = default
)
```

The framework-internal constructor (used by `NostifyFactory.Build`) additionally accepts `IProducer<string, string>?`, `ILogger?`, `ConsumerConfig?`, and `RetryOptions? defaultRetryOptions`. When `defaultRetryOptions` is `null`, it defaults to `new RetryOptions()`. The producer and consumer configuration are null for Cosmos-only builds.

| Parameter | Type | Description |
|-----------|------|-------------|
| `primaryKey` / `repository` | `string` / `NostifyCosmosClient` | Cosmos DB credentials or pre-built client |
| `kafkaUrl` | `string` | Kafka broker URL, or an empty string for a Cosmos-only instance |
| `httpClientFactory` | `IHttpClientFactory` | Factory for outbound HTTP calls |
| `defaultPartitionKeyPath` | `string` | Partition key path for containers (default `/tenantId`) |
| `defaultTenantId` | `Guid` | Default tenant ID for multi-tenant scenarios |
| `logger` | `ILogger?` | Optional structured logger |
| `defaultRetryOptions` | `RetryOptions?` | Default retry configuration; falls back to `new RetryOptions()` |

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `Repository` | `NostifyCosmosClient` | Cosmos DB client wrapper |
| `KafkaProducer` | `IProducer<string, string>` | Kafka producer for event publishing; access throws `NostifyException` when messaging is not configured |
| `DefaultUserId` | `Guid` | Default user for anonymous operations |
| `KafkaUrl` | `string` | Kafka connection URL, or an empty string when messaging is not configured |
| `MaxMessageSize` | `int` | Broker-neutral strict maximum serialized event size in UTF-8 bytes; defaults to `1_000_000` |
| `eventStoreContainerName` | `string` | Event store container name |
| `Logger` | `ILogger?` | Optional structured logger for diagnostic output and retry logging. Set via `NostifyFactory.WithLogger()`. Falls back to `Console.WriteLine` when null. |
| `DefaultRetryOptions` | `RetryOptions` | Default retry configuration applied by retry-enabled default event handlers and bulk command handlers when `allowRetry = true`. Configured via `NostifyFactory.WithCosmos(defaultRetryOptions)`. Defaults to `new RetryOptions()` (3 retries, 1 s exponential backoff, `RetryWhenNotFound = false`). |

## Optional Kafka Configuration

`NostifyFactory.Build()` and `Build<T>()` support Cosmos-only applications without calling `WithKafka()` or `WithEventHubs()`. The generic build skips Kafka topic administration when no broker is configured while retaining Cosmos container initialization. Kafka-dependent publishing, producer access, and consumer creation fail at point of use with an actionable `NostifyException` that identifies the required configuration methods.

## Kafka Consumer Cache

The `Nostify` class maintains a `ConcurrentDictionary<string, IConsumer<string, string>>` for singleton Kafka consumers keyed by consumer group ID.

### GetOrCreateKafkaConsumer

```csharp
public IConsumer<string, string> GetOrCreateKafkaConsumer(string consumerGroup)
```

Returns a cached Kafka consumer for the given consumer group. Creates one lazily on first call using the base `ConsumerConfig` (built by `NostifyFactory`) with the specified `GroupId`. Uses `ConcurrentDictionary.GetOrAdd` for thread safety.

### Dispose

```csharp
public void Dispose()
```

Disposes all cached Kafka consumers (calls `Close()` then `Dispose()` on each). Implements `IDisposable`.

## Key Method Implementations

### PersistEventAsync

Persists a single event to the Cosmos DB event store with failure observability.

Single implementation:

```csharp
public async Task PersistEventAsync(IEvent eventToPersist)
{
    try
    {
        var eventContainer = await GetEventStoreContainerAsync();
        await eventContainer.CreateItemAsync(eventToPersist, eventToPersist.aggregateRootId.ToPartitionKey());
    }
    catch (Exception ex)
    {
        Logger?.LogError(ex, "Failed to persist event in PersistEventAsync. Event: {Event}", JsonConvert.SerializeObject(eventToPersist));
        try
        {
            await HandleUndeliverableAsync(nameof(PersistEventAsync), ex.Message, eventToPersist);
        }
        catch (Exception undeliverableEx)
        {
            // Log but do not rethrow: the original persistence exception is re-thrown below,
            // ensuring the HTTP caller receives the actual failure, not a secondary write error.
            Logger?.LogError(undeliverableEx, "Failed to write undeliverable event in PersistEventAsync");
        }
        throw;
    }
}
```

On any exception from the Cosmos write:
1. Logs the error via `Logger.LogError` (if a logger is configured).
2. Attempts to write the event to the undeliverable events container via `HandleUndeliverableAsync`. If this write also fails, the error is logged and swallowed so it cannot mask the original persistence exception.
3. Re-throws the original exception so the calling HTTP handler still returns a failure response.

### Error Event Publication

`HandleUndeliverableAsync(functionName, errorMessage, eventToHandle)` stores a failed event without publishing an error topic. `HandleUndeliverableWithErrorEventAsync(functionName, errorMessage, eventToHandle, errorEventType)` additionally publishes a `NostifyErrorEvent` using a concrete `ErrorEventType` and a schema-version-2 envelope.

The framework provides parameterless concrete definitions for all stable built-in error names. These preserve existing wire/topic names while allowing EventType resolution to restore canonical CLR definitions. `ErrorCommand` and the four-argument `HandleUndeliverableAsync(..., ErrorCommand?)` overload are obsolete source-compatibility shims:

- Built-in names map to canonical concrete error EventTypes.
- Custom names author schema-version-2 events through a non-legacy ad-hoc error EventType.
- If a custom name has no loaded concrete definition during deserialization, its name and flags survive in the internal legacy EventType adapter; the ad-hoc CLR type itself is not retained.
- Binary compatibility with previously compiled consumers is not guaranteed.

### PublishEventAsync

Persists an event to Cosmos DB and publishes to Kafka. Publishing serializes each `IEvent` with `JsonConvert.SerializeObject(event)`; `Event.ValidateEventMessageSize` uses that exact convention and counts UTF-8 bytes:

```csharp
public async Task PublishEventAsync(Event eventToPublish)
{
    // 1. Get or create event store container
    var container = await CreateEventStoreContainerAsync();
    
    // 2. Persist event to Cosmos DB
    await container.CreateItemAsync(eventToPublish, new PartitionKey(eventToPublish.partitionKey));
    
    // 3. Publish to Kafka topic (topic name = command name)
    var kafkaMessage = new Message<string, string>
    {
        Key = eventToPublish.aggregateRootId.ToString(),
        Value = JsonConvert.SerializeObject(eventToPublish)
    };
    
    await BulkPublisher.ProduceAsync(eventToPublish.command.name, kafkaMessage);
}
```

### RehydrateAsync

Rebuilds aggregate state by replaying events:

```csharp
public async Task<A> RehydrateAsync<A>(Guid aggregateRootId, DateTime? asOfDate = null) 
    where A : NostifyObject, IAggregate, IApplyable, new()
{
    // 1. Get all events for this aggregate
    var events = await GetAllEventsAsync<A>(aggregateRootId);
    
    // 2. Filter by date if specified
    if (asOfDate.HasValue)
    {
        events = events.Where(e => e.timestamp <= asOfDate.Value).ToList();
    }
    
    // 3. Order by timestamp
    events = events.OrderBy(e => e.timestamp).ToList();
    
    // 4. Create new aggregate and apply events
    var aggregate = new A();
    foreach (var @event in events)
    {
        aggregate.Apply(@event);
    }
    
    return aggregate;
}
```

### GetContainerAsync

Gets or creates a Cosmos DB container:

```csharp
public async Task<Container> GetContainerAsync(
    string containerName, 
    string partitionKeyPath = "/tenantId", 
    bool isSagaContainer = false)
{
    var database = Repository.GetDatabase();
    
    var containerProperties = new ContainerProperties
    {
        Id = containerName,
        PartitionKeyPath = partitionKeyPath
    };
    
    // Saga containers need conflict resolution for compensation
    if (isSagaContainer)
    {
        containerProperties.ConflictResolutionPolicy = new ConflictResolutionPolicy
        {
            Mode = ConflictResolutionMode.LastWriterWins,
            ResolutionPath = "/_ts"
        };
    }
    
    var response = await database.CreateContainerIfNotExistsAsync(containerProperties);
    return response.Container;
}
```

### InitContainerAsync

`InitContainerAsync<P, A>` delegates projection container rebuilds to `ProjectionInitializer` and uses a default `loopSize` of 100 so initialization batches stay in line with the framework's other bulk loop sizes.

### GetNextSequenceValueAsync

Atomically increments a sequence:

```csharp
public async Task<long> GetNextSequenceValueAsync(string sequenceName, string partitionKey)
{
    var container = await GetContainerAsync("sequences", "/partitionKey");
    var id = Sequence.GenerateId(sequenceName, partitionKey);
    
    try
    {
        // Attempt to increment existing sequence
        var response = await container.PatchItemAsync<Sequence>(
            id,
            new PartitionKey(partitionKey),
            new[] { PatchOperation.Increment("/currentValue", 1) }
        );
        return response.Resource.currentValue;
    }
    catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
    {
        // Create new sequence starting at 1
        var sequence = new Sequence(sequenceName, partitionKey);
        await container.CreateItemAsync(sequence);
        return 1;
    }
}
```

### BulkApplyAndPersistAsync

Applies and persists a bulk array of Kafka events to projections:

- **`bool allowRetry` overload** — Backwards-compatible. Converts `allowRetry = true` to `new RetryOptions()` (defaults: maxRetries: 3, delay: 1s, exponential backoff 2x) and delegates to the `RetryOptions?` overload. When `false`, passes `null`.
- **`RetryOptions?` overload** — Primary implementation. Deserializes events, groups by partition key, resolves target projection IDs from `idPropertyName` (supports both single `Guid` and `List<Guid>` properties), and uses `CreateApplyAndPersistTask` for each item.
- Returns up to 1000 successfully applied projections.

### BulkPersistEventAsync and BulkPersistEventsAsync

`BulkPersistEventAsync` is the obsolete, Task-returning compatibility API scheduled for removal in v6. It delegates to `BulkPersistEventsAsync` and discards the detailed results.

`BulkPersistEventsAsync` persists a list of events to the event store in configurable batches and returns `IReadOnlyList<BulkPersistEventResult>`:

- The result collection always contains one terminal result per input and preserves input order. `InputIndex` keeps duplicate event IDs unambiguous.
- **`bool allowRetry` overload** — Converts `allowRetry = true` to default `RetryOptions` and delegates to the `RetryOptions?` overload. When `false`, passes `null`.
- **`RetryOptions?` overload** — Writes each item directly through Cosmos `CreateItemAsync`. A 429 is retried according to `RetryOptions`; retry telemetry records attempts, retries, server `RetryAfter`, the last delay, and exhaustion.
- A successful create returns `Created` with Cosmos status, activity ID, request charge, and diagnostics.
- A 409 returns `AlreadyExists`, remains visible as status 409 with conflict metadata, and is considered an idempotent success.
- A terminal 429 returns `RetryExhausted`; other Cosmos and non-Cosmos failures return `Failed`. Expected item failures do not stop siblings or later batches.
- Container-resolution failure returns one failed result for every input. Null input and invalid batch size remain argument errors; empty input returns immediately without container resolution.
- Failed writes are reported to the undeliverable container and, when `publishErrorEvents = true`, through `BulkPersistErrorEventType`. This reporting is best effort: its outcome and exception are attached under `Reporting`, while the original persistence exception remains authoritative.
- Result-aware default command handlers (`GetBulkCreateResultsAsync`, `GetBulkUpdateResultsAsync`, and `GetBulkDeleteResultsAsync`) expose the ordered results unchanged. Their `CountBulk*ResultsAsync` counterparts return `results.Count`, including failed results; callers that need outcome-aware behavior must inspect the result list. Legacy `HandleBulk*Async` count methods are obsolete and scheduled for removal in v6.

`BulkApplyAndPersistAsync` retains its separate projection-oriented retry implementation.

### PersistEventAsync

Persists a single event to the event store:

- **`PersistEventAsync(IEvent)`** — Writes directly through the standard Cosmos SDK single-item path. Failures are still logged, written to the undeliverable container, and re-thrown to the caller.

## Event Store Container Configuration

The event store container is created with:

- **Partition Key**: `/partitionKey` (aggregate type name)
- **TTL**: Disabled (events are permanent)
- **Indexing**: Default policy for query flexibility

## Error Handling

| Exception | Condition |
|-----------|-----------|
| `CosmosException` | Database connectivity or operation failures |
| `ProduceException<string, string>` | Kafka publishing failures |
| `NostifyException` | Invalid aggregate or event configuration |

## Thread Safety

`Nostify` is designed to be thread-safe and can be registered as a singleton in dependency injection. The underlying `CosmosClient` and Kafka `IProducer` are both thread-safe.

## Usage with Dependency Injection

```csharp
// Use NostifyFactory for proper configuration
services.AddSingleton<INostify>(sp => 
    NostifyFactory.Build(
        cosmosConnectionString: "...",
        kafkaUrl: "...",
        databaseName: "MyEventStore"
    )
);
```

## Related Types

- [INostify](INostify.spec.md) - Interface definition
- [NostifyFactory](NostifyFactory.spec.md) - Factory for creating instances
- [NostifyCosmosClient](NostifyCosmosClient.spec.md) - Cosmos DB wrapper
- [Event](Event.spec.md) - Event structure

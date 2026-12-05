# INostify Interface Specification

## Overview

`INostify` is the primary interface for the nostify event-sourcing framework. It provides the main entry point for all operations including event persistence, projection management, saga orchestration, and Cosmos DB interactions.

## Interface Definition

```csharp
public interface INostify
```

## Properties

| Property | Type | Description |
|----------|------|-------------|
| `Repository` | `NostifyCosmosClient` | Cosmos DB client wrapper for database operations |
| `BulkPublisher` | `IProducer<string, string>` | Kafka producer for bulk event publishing |
| `KafkaProducer` | `IProducer<string, string>` | Alias for `BulkPublisher` |
| `DefaultUserId` | `Guid` | Default user ID for events without explicit user |
| `kafkaUrl` | `string` | Kafka broker connection URL |
| `MaxMessageSize` | `int` | Broker-neutral strict maximum serialized event size in UTF-8 bytes; configured through `WithKafka`, with a default interface value of `1_000_000` for source-compatible external implementers |
| `eventStoreContainerName` | `string` | Name of the container storing all events |
| `Logger` | `ILogger?` | Optional structured logger. Set via `NostifyFactory.WithLogger()`. When non-null, used by internal retry logic and diagnostic output instead of `Console.WriteLine`. |
| `DefaultRetryOptions` | `RetryOptions` | Default retry configuration applied by retry-enabled default event handlers and bulk command handlers when `allowRetry = true`. Configured via `NostifyFactory.WithCosmos(defaultRetryOptions)`. Defaults to `new RetryOptions()` (3 retries, 1 s exponential backoff, `RetryWhenNotFound = false`). |

## Methods

### Kafka Consumer Management

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetOrCreateKafkaConsumer` | `IConsumer<string, string> GetOrCreateKafkaConsumer(string consumerGroup)` | Returns a singleton Kafka consumer for the given consumer group. Creates lazily on first call, cached for subsequent calls. |

### Event Publishing

| Method | Signature | Description |
|--------|-----------|-------------|
| `PublishEventAsync` | `Task PublishEventAsync(Event eventToPublish)` | Persists event to Cosmos DB and publishes to Kafka topic |

### Event Retrieval

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetAllEventsAsync<A>` | `Task<List<Event>> GetAllEventsAsync<A>(Guid aggregateRootId) where A : IAggregate` | Retrieves all events for an aggregate root |
| `GetAllEventsAsync<A>` | `Task<List<Event>> GetAllEventsAsync<A>(List<Guid> aggregateRootIds) where A : IAggregate` | Retrieves all events for multiple aggregate roots |
| `GetEventByIdAsync<A>` | `Task<Event?> GetEventByIdAsync<A>(Guid aggregateRootId, string eventId) where A : IAggregate` | Retrieves a specific event by ID |

### Aggregate Rehydration

| Method | Signature | Description |
|--------|-----------|-------------|
| `RehydrateAsync<A>` | `Task<A> RehydrateAsync<A>(Guid aggregateRootId, DateTime? asOfDate = null) where A : NostifyObject, IAggregate, IApplyable, new()` | Rebuilds aggregate state from event stream |
| `RehydrateAsync<A>` | `Task<List<A>> RehydrateAsync<A>(List<Guid> aggregateRootIds, DateTime? asOfDate = null) where A : NostifyObject, IAggregate, IApplyable, new()` | Rebuilds multiple aggregates from event streams |

### Container Operations

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetContainerAsync` | `Task<Container> GetContainerAsync(string containerName, string partitionKeyPath = "/tenantId", bool isSagaContainer = false)` | Gets or creates a Cosmos DB container |
| `DeleteContainerAsync` | `Task DeleteContainerAsync(string containerName)` | Deletes a Cosmos DB container |
| `CreateEventStoreContainerAsync` | `Task<Container> CreateEventStoreContainerAsync()` | Creates the event store container with appropriate configuration |

### Current State Operations

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetCurrentStateAsync<A>` | `Task<A?> GetCurrentStateAsync<A>(Guid id) where A : IAggregate` | Retrieves current state from projection container |
| `GetCurrentStateAsync<A>` | `Task<List<A>> GetCurrentStateAsync<A>(List<Guid> ids) where A : IAggregate` | Retrieves current state for multiple aggregates |
| `GetAllAsync<T>` | `Task<List<T>> GetAllAsync<T>(string containerName) where T : IUniquelyIdentifiable` | Retrieves all items from a container |
| `UpsertCurrentStateAsync<A>` | `Task<A> UpsertCurrentStateAsync<A>(A aggregateState) where A : IAggregate` | Persists current state to projection container |
| `UpsertCurrentStateAsync<A>` | `Task<List<A>> UpsertCurrentStateAsync<A>(List<A> aggregateStates) where A : IAggregate` | Persists multiple current states |

### Projection Operations

| Method | Signature | Description |
|--------|-----------|-------------|
| `UpsertProjectionAsync<P>` | `Task<P> UpsertProjectionAsync<P>(P projection) where P : IProjection` | Persists a projection to its container |
| `UpsertProjectionAsync<P>` | `Task<List<P>> UpsertProjectionAsync<P>(List<P> projections) where P : IProjection` | Persists multiple projections |
| `GetProjectionAsync<P>` | `Task<P?> GetProjectionAsync<P>(Guid id) where P : IProjection` | Retrieves a projection by ID |
| `DeleteProjectionAsync<P>` | `Task DeleteProjectionAsync<P>(Guid id) where P : IProjection` | Deletes a projection by ID |
| `InitContainerAsync<P, A>` | `Task InitContainerAsync<P, A>(string partitionKeyPath = "/tenantId", int loopSize = 100)` | Rebuilds a projection container in batches of 100 by default to stay aligned with other loop-sized bulk operations |

### Bulk Apply and Persist

| Method | Signature | Description |
|--------|-----------|-------------|
| `BulkApplyAndPersistAsync<P>` | `Task<List<P>> BulkApplyAndPersistAsync<P>(Container, string, string[], bool, bool)` | Applies and persists a bulk array of Kafka events. The `bool allowRetry` overload converts to `new RetryOptions()` (defaults: maxRetries: 3, delay: 1s, exponential backoff 2x) and delegates to the `RetryOptions` overload. |
| `BulkApplyAndPersistAsync<P>` | `Task<List<P>> BulkApplyAndPersistAsync<P>(Container, string, string[], RetryOptions?, bool)` | Applies and persists a bulk array of Kafka events with configurable retry. When `retryOptions` is provided, uses `RetryableContainer` for per-item retry. |

### Bulk Event Persistence

| Method | Signature | Description |
|--------|-----------|-------------|
| `BulkPersistEventAsync` | `Task BulkPersistEventAsync(List<IEvent> events, int? batchSize = null, bool allowRetry = false, bool publishErrorEvents = false)` | Obsolete compatibility API scheduled for removal in v6. Persists events and discards the detailed results. |
| `BulkPersistEventAsync` | `Task BulkPersistEventAsync(List<IEvent> events, int? batchSize, RetryOptions? retryOptions, bool publishErrorEvents = false)` | Obsolete compatibility API scheduled for removal in v6. Delegates to the result-aware API and discards its results. |
| `BulkPersistEventsAsync` | `Task<IReadOnlyList<BulkPersistEventResult>> BulkPersistEventsAsync(List<IEvent> events, int? batchSize = null, bool allowRetry = false, bool publishErrorEvents = false)` | Returns exactly one terminal result per input, in input order. The `bool allowRetry` overload converts `true` to default `RetryOptions` and delegates to the configurable overload. |
| `BulkPersistEventsAsync` | `Task<IReadOnlyList<BulkPersistEventResult>> BulkPersistEventsAsync(List<IEvent> events, int? batchSize, RetryOptions? retryOptions, bool publishErrorEvents = false)` | Persists events in configurable batches and exposes each event ID, input index, outcome, Cosmos status and diagnostics, conflict details, retry telemetry, primary failure, and secondary failure-reporting status. |

`BulkPersistEventResult.IsSuccess` is true for `Created` and `AlreadyExists`. A Cosmos 409 is therefore an observable idempotent success rather than a discarded exception. A terminal 429 is `RetryExhausted` and includes the actual attempt count, retry count, server retry-after value, and last applied delay. Other item failures are returned as `Failed`. Container-resolution failures produce one failed result for every input; empty input returns an empty collection without resolving Cosmos. Undeliverable/error-event reporting is best effort and recorded separately, so it cannot hide or replace the primary persistence failure.

### Single Event Persistence

| Method | Signature | Description |
|--------|-----------|-------------|
| `PersistEventAsync` | `Task PersistEventAsync(IEvent eventToPersist)` | Persists one event directly with the standard Cosmos SDK create path, while still logging and routing failures to the undeliverable container before re-throwing. |

### Undeliverable and Error Events

| Method | Signature | Description |
|--------|-----------|-------------|
| `HandleUndeliverableAsync` | `Task HandleUndeliverableAsync(string functionName, string errorMessage, IEvent eventToHandle)` | Stores the failed event without publishing a separate error event. |
| `HandleUndeliverableWithErrorEventAsync` | `Task HandleUndeliverableWithErrorEventAsync(string functionName, string errorMessage, IEvent eventToHandle, ErrorEventType errorEventType)` | Stores the failed event and publishes a schema-version-2 `NostifyErrorEvent` using the supplied typed error metadata. |
| `HandleUndeliverableAsync` (obsolete) | `Task HandleUndeliverableAsync(string functionName, string errorMessage, IEvent eventToHandle, ErrorCommand? errorCommand)` | Source-compatible adapter. Built-in names map to canonical concrete error types; custom names author schema-version-2 events through an ad-hoc non-legacy error type. |

The modern publication method has a distinct name to prevent optional-overload ambiguity with historical calls that omitted the old fourth argument. `ErrorCommand` compatibility is source-level only; binary compatibility is not guaranteed.

### Saga Operations

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetSagaAsync` | `Task<Saga?> GetSagaAsync(Guid sagaId)` | Retrieves a saga by ID |
| `UpsertSagaAsync` | `Task<Saga> UpsertSagaAsync(Saga saga)` | Persists a saga to the saga container |

### Sequence Operations

| Method | Signature | Description |
|--------|-----------|-------------|
| `GetNextSequenceValueAsync` | `Task<long> GetNextSequenceValueAsync(string sequenceName, string partitionKey)` | Atomically increments and returns next sequence value |
| `GetSequenceRangeAsync` | `Task<SequenceRange> GetSequenceRangeAsync(string sequenceName, string partitionKey, int count)` | Reserves a range of sequence values |

## Usage Example

```csharp
// Inject INostify via dependency injection
public class OrderCommandHandler
{
    private readonly INostify _nostify;
    
    public OrderCommandHandler(INostify nostify)
    {
        _nostify = nostify;
    }
    
    public async Task HandleCreateOrder(CreateOrderCommand command)
    {
        // Create and publish event
        var @event = new Event(
            command,
            command.OrderId,
            command.Payload,
            command.UserId
        );
        
        await _nostify.PublishEventAsync(@event);
    }
    
    public async Task<Order> GetOrder(Guid orderId)
    {
        // Rehydrate from event stream
        return await _nostify.RehydrateAsync<Order>(orderId);
    }
}
```

## Related Types

- [Nostify](Nostify.spec.md) - Default implementation
- [NostifyFactory](NostifyFactory.spec.md) - Factory for creating instances
- [NostifyCosmosClient](NostifyCosmosClient.spec.md) - Cosmos DB client wrapper
- [Event](Event.spec.md) - Event data structure
- [Saga](Saga.spec.md) - Saga orchestration

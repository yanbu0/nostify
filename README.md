
# nostify

## Overview

`nostify` provides a framework for creating event driven microservices implementing the CQRS/ES pattern. It leverages Azure Functions for scalability and Cosmos DB for data storage, making it suitable for applications requiring high throughput and low latency. It also assumes some basic familiarity with domain driven design. For a practical demonstration, see the [nostify-example repository](https://github.com/yanbu0/nostify-example) which showcases microservices built with this framework.

## Features

- CQRS Implementation: Separates command and query responsibilities to optimize performance and maintainability.

- Event Sourcing: Utilizes events to represent state changes, enabling traceability and auditability.

- Messaging bus can leverage Kafka or Event Hubs as needed for massive event throughput.

- Azure Functions Integration: Scales automatically to handle varying loads, ensuring high availability.

- Cosmos DB Storage: Provides a globally distributed, multi-model database for storing aggregates and projections.

- Multi-tenant by default, ideal for SaaS applications

- Flexible Cross-Service Event Requests: Fetch events from external microservices via **HTTP**, **Kafka**, or **gRPC** using a unified fluent API (`ExternalDataEventFactory`). Choose the transport that fits your architecture — synchronous HTTP for simplicity, async Kafka for decoupled high-throughput message streaming, or gRPC for low-latency binary streaming between services.

## Table of Contents

1. [Overview](#overview)
2. [Features](#features)
3. [Current Status](#current-status)
   - 3.1 [Updates](#updates)
   - 3.2 [Coming Soon](#coming-soon)
4. [Getting Started](#getting-started)
5. [Using The Templates](#using-the-templates)
   - 5.1 [Install and Inspect the Templates](#install-and-inspect-the-templates)
   - 5.2 [Create a Service](#create-a-service)
   - 5.3 [Add an Aggregate](#add-an-aggregate)
   - 5.4 [Add a Projection](#add-a-projection)
   - 5.5 [Create a gRPC Gateway](#create-a-grpc-gateway)
   - 5.6 [Update or Remove the Templates](#update-or-remove-the-templates)
6. [Architecture](#architecture)
7. [Why????](#why)
8. [Concepts](#concepts)
   - 7.1 [Service](#service)
   - 7.2 [gRPC Event Request Server](#grpc-event-request-server)
   - 7.3 [Aggregate](#aggregate)
   - 7.4 [Projection](#projection)
   - 7.5 [Event](#event)
   - 7.6 [Command](#command)
   - 7.7 [Saga](#saga)
9. [Setup](#setup)
10. [Basic Tasks](#basic-tasks)
   - 10.1 [Initializing Current State Container](#initializing-current-state-container)
   - 10.2 [Querying](#querying)
   - 10.3 [Create New Aggregate](#create-new-aggregate)
   - 10.4 [Update Aggregate](#update-aggregate)
   - 10.5 [Delete Aggregate](#delete-aggregate)
   - 10.6 [Create New Projection Container](#create-new-projection-container)
   - 10.7 [Create New Projection](#create-new-projection)
   - 10.8 [Update Projection](#update-projection)
   - 10.9 [Delete Projection](#delete-projection)
   - 10.10 [Event Handlers](#event-handlers)
   - 10.11 [Topics](#topics)
11. [Advanced Features](#advanced-features)
    - 11.1 [Error Handling and Undeliverable Events](#error-handling-and-undeliverable-events)
    - 11.2 [Retry Logic with RetryableContainer](#retry-logic-with-retryablecontainer)
    - 11.3 [Bulk Operations and Performance](#bulk-operations-and-performance)
    - 11.4 [Advanced Querying and Cosmos Extensions](#advanced-querying-and-cosmos-extensions)
    - 11.5 [Testing Utilities](#testing-utilities)
    - 11.6 [Projection Initialization and External Data](#projection-initialization-and-external-data)
    - 11.7 [Rehydration and Point-in-Time Queries](#rehydration-and-point-in-time-queries)
    - 11.8 [Saga Pattern Implementation](#saga-pattern-implementation)
    - 11.9 [Container Management](#container-management)
    - 11.10 [Sequential Number Generation](#sequential-number-generation)
    - 11.11 [Validation System](#validation-system)
12. [Performance Considerations](#performance-considerations)
    - 12.1 [Bulk Operations](#bulk-operations)
    - 12.2 [Query Optimization](#query-optimization)
    - 12.3 [Memory Management](#memory-management)
    - 12.4 [Event Store Optimization](#event-store-optimization)

## Current Status
 
### Updates
  
- 5.6.0
    - **Configurable Kafka Message Limits**: Additive `WithKafka` overloads accept an optional maximum event-message size. Nostify persists the broker-neutral value as `MaxMessageSize`; when omitted, it records the verified librdkafka default of `1_000_000` bytes without overriding Kafka's authoritative setting.
    - **Complete-Event Size Validation**: `Event.ValidateEventMessageSize(...)` measures the complete Kafka-format JSON event in UTF-8 bytes and requires it to be strictly smaller than the configured maximum. `EventFactory` applies this validation to every creation path by default, while `NoValidate()` disables both payload and message-size validation.
    - **Safe Opt-In Payload Truncation**: `EventFactory.TruncatePayload()` recursively processes the largest payload strings as needed, preserving Unicode scalar boundaries and leaving more than 1,024 bytes below the maximum. It throws without mutating the original payload when the event cannot be made small enough.
    - Cleaned up package references
- 5.5.0
    - **Event-Aware Current-State Rebuilds**: `RebuildCurrentStateContainerAsync` can restrict replay to selected event types, and durable aggregate rebuilds automatically process only event types handled by the aggregate being rebuilt.
    - **Compatible Legacy Event Filtering**: Event-type queries prefer canonical `eventType.name` metadata while falling back to legacy `command.name` only when canonical metadata is absent or null.
    - **Correct Multi-Type Queries**: Fixed `WhereEventTypeNameIn` filtering so current-state rebuilds correctly match every requested event type.
- 5.4.0
    - **Complete Bulk Persistence Results**: `BulkPersistEventsAsync` returns one ordered `BulkPersistEventResult` for every input, including the event ID and input index for reliable correlation even when IDs repeat.
    - **Bulk Persistence Compatibility**: The singular `BulkPersistEventAsync` overloads retain their original `Task` return type, are obsolete for removal in v6, and delegate to `BulkPersistEventsAsync` while discarding detailed results.
    - **Observable Cosmos Outcomes**: Results expose Cosmos status, substatus, activity ID, request charge, diagnostics, and explicit 409 conflict details. Existing events are reported as the idempotent `AlreadyExists` success outcome.
    - **Retry Exhaustion Telemetry**: Throttled writes expose attempt and retry counts, server retry-after information, last delay, and a distinct `RetryExhausted` outcome when 429 retries are exhausted.
    - **No Swallowed Bulk Failures**: Primary persistence failures remain authoritative and are returned separately from best-effort undeliverable/error-event reporting failures.
    - **Result-First Bulk Command Handlers**: `GetBulkCreateResultsAsync`, `GetBulkUpdateResultsAsync`, and `GetBulkDeleteResultsAsync` expose every persistence result. `CountBulk*ResultsAsync` returns the result count, while legacy `HandleBulk*Async` count methods are obsolete and will be removed in v6.
- 5.3.0
    - **Event-Aware Validation**: `RequiredFor`, `OnlyFor`, and `TogetherFor` support event-specific payload validation, including type-based event declarations.
    - **Protected Aggregate IDs**: `AggregateRootId` prevents event payloads from changing an aggregate's identity.
    - **Safer Client Payloads**: `RejectFromClient` blocks server-managed properties from client-originated events.
    - **Recursive Validation**: Validation now traverses nested aggregate objects and handles enum payload values consistently.
    - **Validation Interface Compatibility**: `INostifyValidation` retains its published `Commands` member and provides `Events` as a default alias for existing implementations.
- 5.2.2
    - **Stable Durable Rebuild Paging**: Aggregate current-state rebuilding and destructive or rolling projection initialization page aggregate IDs with a last-seen-ID cursor (`id > lastSeenId`) instead of `Skip`/`Take` offsets, so concurrent inserts or deletes no longer shift offsets and cause IDs in later pages to be skipped or processed twice. IDs inserted behind the cursor are outside the active scan. `DurableCurrentStatePageInfo`, `DurableInitPageInfo`, and `DurablePartitionInitPageInfo` carry an optional `LastSeenId`; `GetIdsForPartition(PartitionKey, Guid?)` likewise uses the cursor directly.
- 5.2.0
    - **Rolling Durable Projection Initialization**: Durable projection initialization can rebuild and upsert projections without deleting the container, allowing new projection fields to be backfilled without planned service disruption.
    - **Selective Property Backfills**: Rolling initialization can replay only events containing selected payload properties and update only those fields on existing projections while fully reconstructing missing documents.
    - **Optimistic Concurrency Protection**: Rolling writes use ETag-guarded retries with exponential backoff and an unconditional final write after bounded conflicts, while Cosmos throttling retries remain independent.
    - **Projection Template Support**: Generated projection initializers include the rolling HTTP endpoint, orchestrator, and batch activity alongside the existing destructive initialization flow.
- 5.1.0
    - **Safer Durable Projection Wiring**: Added `DurableTenantInitActivityNames` as the preferred, validated way to group tenant initialization activity names while retaining the positional-string overload and existing Durable Function names and payloads.
    - **Deterministic Projection Rebuilds**: Durable projection batches now retrieve events through `IQueryExecutor` and replay equal-timestamp events by event ID for stable ordering. Tenant partitioning remains limited to aggregate-ID discovery in the current-state container; event retrieval continues to use the event store's `aggregateRootId` partition key.
    - **Replay-Safe Progress Visibility**: Projection templates pass `context.CreateReplaySafeLogger(...)` so deletion, tenant count, processed count, and completion progress can be logged without replay duplicates.
- 5.0.2
    - **Optional Messaging Configuration**: `Build()` and `Build<T>()` support Cosmos-only applications when neither `WithKafka()` nor `WithEventHubs()` is called. Generic builds skip Kafka topic administration while preserving Cosmos initialization.
    - **Actionable Messaging Errors**: Kafka producer access, publishing, and consumer creation fail at point of use with a clear `NostifyException` when messaging is not configured. Disposal remains safe and idempotent for Cosmos-only instances.
- 5.0.1
    - Migrated framework error events to canonical `ErrorEventType` definitions while preserving stable topic names, stored Saga JSON compatibility, and obsolete `ErrorCommand` source compatibility.
- 5.0.0 (BREAKING CHANGES!)
    - **EventType Is the Canonical Event Metadata**: New events use concrete `EventType` classes. `EventFactory` exposes only `EventType`-based `Create<T>(...)` and `CreateNullPayloadEvent(...)` signatures; the obsolete `NostifyCommand` factory overloads were removed. Legacy event envelopes and the obsolete `IEvent.command` alias remain readable for migration compatibility, but new code should use `IEvent.eventType`.
    - **Logical Name Is the Wire Identity**: `eventType.name` is the sole persisted event-type identity and uses ordinal, case-sensitive matching. Serialized event-type metadata contains `name`, `isNew`, and `allowNullPayload`. A unique loaded concrete `EventType` is restored by exact name, unknown names use the legacy adapter, and duplicate exact names fail with a descriptive configuration error.
    - **Attribute-Based Event Dispatch (Preferred)**: `ApplyEventsAttribute` enables declarative handlers such as `[ApplyEvents(typeof(Create_Order))]`. Type and string declarations are normalized to the same logical-name cache, so legacy command-only events dispatch without reloading Cosmos DB. Dispatch checks attribute handlers first, typed `Apply(SpecificEventType, IEvent)` overloads second, and the `protected virtual Apply(EventType, IEvent)` catch-all last.
    - **Safe External-Event Hydration**: `ExternalDataEventFactory<P>` now removes events that `P` cannot apply by default across same-service, HTTP, Kafka, and gRPC results. Handler metadata is cached, filtering occurs before dependent hydration, and compatibility fallback retains all events with a warning when a finite handler set cannot be inferred. Pass `removeNonAppliedEvents: false` only when custom catch-all dispatch intentionally needs every event.
    - **Bulk Delete EventType Filter Fix**: Aggregate and projection bulk-delete handlers now apply their `eventTypeFilter` before selecting IDs for deletion. This prevents unrelated logical event types that share the same Kafka topic from causing entities to be deleted.
    - **Async-Only Default Handlers**: Obsolete non-async wrappers were removed from `DefaultCommandHandler` and `DefaultEventHandlers`. Use the corresponding `...Async` methods for single and bulk command/event handling.
    - **Fail-Fast Startup Configuration**: `NostifyFactory.Build()` validates required Cosmos and Kafka/Event Hubs settings immediately. The default Cosmos partition-key path is now `/tenantId`.
    - **Durable Initialization Is Now the Template Default**: New service and aggregate templates generate `DurableCurrentStateInitializer<TAggregate>` orchestration for aggregate current-state rebuilds, and the projection template generates `DurableProjectionInitializer<TProjection, TAggregate>` orchestration by default. Generated initializers include start, cancel/purge, orchestration, tenant paging, and batch-processing functions instead of the former non-durable initialization flow.
    - **Nullable and Failure Contracts**: `IHttpClientFactory` is nullable unless `WithHttp(...)` is configured; HTTP-dependent operations fail with clear configuration errors. Apply-and-persist and default-handler results that may be absent are annotated as nullable, and malformed or missing event payloads now produce explicit `InvalidOperationException` failures.
    - **Runtime Reliability**: Event/topic comparisons use ordinal semantics, structured logging was hardened, update handling avoids unnecessary serialization and patch work, and `NostifyCosmosClient` now implements `IDisposable`.
    - **Strict Release Build Policy**: Repository builds enable nullable reference types, recommended analyzers, build-time code-style enforcement, deterministic/CI builds, warnings as errors, and XML documentation warnings as errors for public APIs.
    - **Expanded Regression Coverage**: Release hardening added broad coverage for dispatch, serialization, retry and paging behavior, validation, durable initialization, default handlers, configuration failures, disposal, and nullable edge cases.
 
- 4.x Highlights
    - **Durable Projection Initialization**: Introduced `DurableProjectionInitializer<TProjection, TAggregate>` and related helpers for large-scale, orchestrated projection initialization using Azure Durable Functions, including retry options for both orchestration activities and Cosmos DB operations.
    - **RetryableContainer and RetryOptions**: Added `IRetryableContainer` with robust 429/404 retry handling and configurable `RetryOptions` (exponential backoff, logging hooks), then wired these through default handlers and bulk operations (`ApplyAndPersistAsync`, `BulkPersistEventAsync`, `BulkApplyAndPersistAsync`).
    - **ExternalDataEventFactory and Cross-Service Event Requests**: Delivered a fluent builder for external data event gathering, plus HTTP, Kafka, and gRPC-based event requestors (including async Kafka request-response, gRPC mapping helpers, and a `dotnet new nostifyGrpc` template for centralized gRPC event request servers).
    - **Bulk Operation Improvements and Idempotency**: Hardened bulk create/update/delete paths with 409 Conflict idempotent handling, safer undeliverable event persistence, and retry-aware bulk helpers in `RetryableContainer`.
    - **Query and Sequence Enhancements**: Added paged query support for `IQueryable`/`IOrderedQueryable` with `IQueryExecutor` abstraction, and introduced the `Sequence` API for partition-scoped sequential number generation (including bulk sequence reservation).
    - **Azure Event Hubs Support**: Added `WithEventHubs()` method to use during startup to enable using Azure Event Hubs as an alternative to Kafka for event messaging. See [Topics](#topics) for combining commands with eventTypeFilter.
  

### Coming Soon

- Enhanced saga orchestration patterns
- Additional query optimization features
- Additional messaging bus support (currently just Kafka or Event Hubs)
    - RabbitMQ
    - Redis streams


## Getting Started

To run locally you will need to install some dependencies:

- Azurite: `npm install -g azurite`

- Azurite VS Code Extension: <https://marketplace.visualstudio.com/items?itemName=Azurite.azurite>

- Docker Desktop: <https://www.docker.com/products/docker-desktop/>

- Confluent CLI: <https://docs.confluent.io/confluent-cli/current/install.html> 
  - To run: `confluent local kafka start`
  - To add topic: `confluent local kafka topic create <Topic Name>`

- Cosmos Emulator: <https://learn.microsoft.com/en-us/azure/cosmos-db/how-to-develop-emulator?tabs=windows%2Ccsharp&pivots=api-nosql>

- .NET 10 SDK: <https://dotnet.microsoft.com/download/dotnet/10.0>

### Running tests

The ordinary unit suite does not require external infrastructure:

```powershell
dotnet test ./nostify.Tests/nostify.Tests.csproj
```

Kafka integration tests live in a separate project and run only when that project is explicitly selected. The tracked default broker is `localhost:9092`. To override it locally, create an ignored `nostify.IntegrationTests/local.appsettings.json` file:

```json
{
  "KAFKA_UNIT_TESTING_BOOTSTRAP_SERVERS": "localhost:54165"
}
```

Configuration precedence is environment variables, then `local.appsettings.json`, then tracked `appsettings.json`. Run all Kafka integration tests with:

```powershell
dotnet test ./nostify.IntegrationTests/nostify.IntegrationTests.csproj --filter "Dependency=Kafka"
```

The integration fixture does not silently skip an unavailable dependency. Explicitly selected Kafka tests fail with the configured broker, timeout, and override setting in the error message. Temporary topics and consumer groups use run-unique names, and topic cleanup is best effort.

A second Cosmos integration set uses Testcontainers to pull and start the Linux Cosmos DB Emulator automatically. It requires Docker Desktop (or another reachable Linux Docker daemon), but it does not require a separately installed emulator or fixed host port. Run it with:

```powershell
dotnet test ./nostify.IntegrationTests/nostify.IntegrationTests.csproj --filter "Dependency=CosmosDocker"
```

The fixture creates a run-unique database and uses Nostify's Newtonsoft serializer. The suite retains its Cosmos SDK, ApplyAndPersist, and serializer checks and additionally exercises public Nostify workflows: `Build<T>()` auto-provisioning (including aggregate, projection, event-store, sequence, and undeliverable containers with their partition-key/TTL contracts) and selected-property durable rolling initialization over persisted event and projection documents. Rolling replay is scoped to the aggregate-root partition, and final state is verified with point reads. Broader typed LINQ scenarios remain excluded because the Linux vNext preview emulator can fail typed responses with `Unknown JsonNodeType: Unknown`. The same filtered suite runs on GitHub-hosted Linux runners through the `Cosmos Docker Integration Tests` workflow.

The original tests for a pre-running Cosmos endpoint remain available with `--filter "Dependency=Cosmos"` and use the layered `IntegrationTesting:Cosmos` settings.

## Using The Templates

The `nostify` NuGet package includes four .NET templates. Use the service template to start a new Azure Functions microservice, then use the aggregate and projection item templates to extend that service. The gRPC template is optional and creates a standalone event-request gateway.

| Template | Short name | Purpose |
|----------|------------|---------|
| Nostify Template | `nostify` | Creates an Azure Functions service with an initial aggregate, command and event handlers, queries, tests, and local configuration. |
| Nostify Aggregate | `nostifyAggregate` | Adds another aggregate and its handlers, queries, tests, and durable current-state initializer to an existing service. |
| Nostify Projection | `nostifyProjection` | Adds a projection, query handlers, event handlers, and durable projection initializer to an existing service. |
| Nostify gRPC Server | `nostifyGrpc` | Creates a standalone ASP.NET Core gRPC gateway for cross-service event requests. |

### Install and Inspect the Templates

Install the templates from NuGet:

```powershell
dotnet new install nostify
```

Confirm that they are available and inspect the current options for any template:

```powershell
dotnet new list nostify
dotnet new nostify --help
dotnet new nostifyAggregate --help
dotnet new nostifyProjection --help
dotnet new nostifyGrpc --help
```

To test unreleased template changes from a local clone of this repository, install the package project instead:

```powershell
dotnet new install .\templates
```

### Create a Service

Create a directory for the service, enter it, and run the service template. `--aggregateName` is required. `--port` defaults to `7071`; `--eventHubs` switches the generated messaging configuration from Kafka to Azure Event Hubs.

```powershell
mkdir OrderService
cd OrderService
dotnet new nostify --aggregateName Order --port 7071

dotnet restore
dotnet build
```

To generate the Event Hubs variant:

```powershell
dotnet new nostify --aggregateName Order --port 7071 --eventHubs true
```

The generated service includes:

- An Azure Functions isolated-worker project and startup configuration.
- A base aggregate with create, update, delete, and bulk command/event handlers.
- Get-one, get-all, and event-stream rehydration queries.
- A durable current-state rebuild initializer under the aggregate's `Admin` directory.
- Unit-test stubs, Kafka event-request handlers, and the event-request gRPC contract.
- `local.settings.json` values for local Cosmos DB, Azurite, messaging, throughput, logging, and retry behavior.

Before running the service, review `local.settings.json`. The generated values assume local emulators and must not be treated as production secrets. In particular, set the Cosmos endpoint/key and either `BrokerList` for Kafka or the Event Hubs connection settings. With the prerequisites in [Getting Started](#getting-started) running, start the Functions host with:

```powershell
func start --port 7071
```

### Add an Aggregate

Run the aggregate item template from the service's `Aggregates` directory. The service name must match the generated root namespace (for example, `OrderService`), because it is used in generated namespaces. The aggregate template intentionally does not emit another project file.

```powershell
cd .\Aggregates
dotnet new nostifyAggregate --aggregateName Shipment --serviceName OrderService
cd ..
dotnet build
```

The new aggregate contains its domain/base classes, event types, single and bulk command handlers, event handlers, queries, test stubs, and a durable current-state initializer. Add the generated test files to a dedicated test project if your solution keeps tests separate from the Functions project.

### Add a Projection

Run the projection item template from the service's `Projections` directory. Its base aggregate must already exist in the service. The generated projection inherits from that aggregate's base class, so spelling and casing must match the aggregate type.

```powershell
cd .\Projections
dotnet new nostifyProjection --aggregateName Order --projectionName OrderSummary --serviceName OrderService
cd ..
dotnet build
```

The template creates the projection model, get-one/get-all queries, handlers for the base aggregate's single and bulk events, an example external-event handler, and a durable projection initializer. Customize the model and event-application logic, then remove or replace the example handler. Projections that combine other aggregates must also implement their external-data retrieval logic as described in [Projection Initialization and External Data](#projection-initialization-and-external-data).

### Create a gRPC Gateway

The optional gRPC template creates a separate ASP.NET Core project. `--name` controls the output project and namespace, `--service` registers the first backend service, and `--port` defaults to `5090`.

```powershell
dotnet new nostifyGrpc --name MyApp.Grpc --service OrderService --port 5090
cd MyApp.Grpc
dotnet restore
dotnet run
```

After generation, replace the placeholder Cosmos configuration in `appsettings.json`, add any additional backend services, and configure API-key security if needed. See [gRPC Event Request Server](#grpc-event-request-server) for the generated structure, service routing, security, and client configuration.

### Update or Remove the Templates

Re-running installation updates the installed template package to the latest available version:

```powershell
dotnet new install nostify --force
```

Remove all templates installed by the package with:

```powershell
dotnet new uninstall nostify
```

Template generation is not a merge operation. Updating the package does not rewrite existing services, aggregates, projections, or gateways; it only affects future `dotnet new` commands. Commit or otherwise back up the working tree before generating into a directory that already contains files, and review all generated code and configuration before deployment.

## Architecture

The library is designed to be used in a microservice pattern (although not necessarily required) using an Azure Function App api and Cosmos as the event store. Kafka (or Azure Event Hubs) serves as the messaging backplane, and projections are stored in Cosmos DB.

You should set up a Function App and Cosmos DB per Aggregate Microservice.

Projections that contain data from multiple Aggregates can be updated by Event Handlers from other microservices. Why would this happen? Well say you have a Bank Account record. If we were using a relational database for a data store we'd have to either run two queries or do a join to get the Bank Account and the name of the Account Manager. Using the CQRS model, we can "pre-render" a projection that contains both the account info and the account manager info without having to join tables together. This example is obviously very simple, but in a complex environment where you're joining together dozens of tables to create a DTO to send to the user interface and returning 100's of thousands or millions of records, this type of architecture can dramatically improve BOTH system performance and throughput. Reference architecture diagram:

![Architecture Diagram](https://raw.githubusercontent.com/yanbu0/nostify/main/readme_assets/architecture-diagram.png)

## Why????

When is comes to scaling there are two things to consider: speed and throughput. "Speed" meaning the quickness of the individual action, and "throughput" meaning the number of concurrent actions that can be performed at the same time. Using `nostify` addresses both of those concerns.  

Speed really comes into play only on the query side for most applications. Thats a large part of the concept behind the CQRS pattern. By seperating the command side from the query side you essentially deconstruct the datastore that would traditionally be utilizing a RDBMS in order to create materialized views of various projections of the aggregate. Think of these views as "pre-rendered" views in a traditional relational database. In a traditional database a view simplifies queries but still runs the joins in real time when data is requested. By materializing the view, we denormalize the data and accept the increased complexity associated with keeping the data accurate in order to massively decrease the performance cost of querying that data. In addition, we gain flexibility by being able to appropriately resource each container to give containers being queried the hardest more resources.

Throughput is the other half of the equation. If you were using physical architecture, you'd have an app server talking to a separate database server serving up your application. The app server say has 4 processors with 8 cores each, so there is a limitation on the number of concurrent tasks that can be performed. We can enhance throughput through proper coding, using parallel processing, and non-blocking code, but there is at a certain point a physical limit to the number of things that can be happening at once. With `nostify` and the use of Azure Functions, this limitation is removed other than by cost. If 1000 queries hit at the same moment in time, 1000 instances of an Azure Function spin up to handle it. You're limited more by cost than physical hardware.

## Concepts

### Service

A service in `nostify` is a stand alone mini-application that encapsulates a group of aggregates and projections and the logic for handling state changes to them.  Generally speaking, a single service should encapsulate the logic for a single domain context if you're embracing the microservices pattern.

A service template will contain the directory structure, class files, and code to handle basic Create, Update, and Delete commands as well as some basic queries out of the box.

#### Create

```powershell

dotnet new nostify -ag <Your_Aggregate_Name> -p <Port Number To Run on Locally>
```

### gRPC Event Request Server

When running multiple nostify microservices, you may want a **centralized gRPC gateway** that serves event-request queries for all backend services through a single endpoint. The `nostifyGrpc` template generates a complete ASP.NET Core gRPC server project that:

- Implements `EventRequestService.EventRequestServiceBase` with a `UnifiedGrpcEventRequestService` that routes requests by `service_name` to the correct backend's event store
- Dynamically registers services from `appsettings.json` — add new backends without changing code
- Optionally secures the endpoint with API key validation via a gRPC interceptor

#### Create

```powershell
dotnet new nostifyGrpc -n <Your_Project_Name> -s <First_Service_Name> -p <Port_Number>
```

Example:

```powershell
dotnet new nostifyGrpc -n MyApp.Grpc -s OrderService -p 5090
cd MyApp.Grpc
dotnet restore
```

#### Parameters

| Parameter | Short | Default | Description |
|-----------|-------|---------|-------------|
| `--name` | `-n` | _GrpcServerName_ | Project name (used for namespace, folder, and csproj) |
| `--service` | `-s` | MyService | Name of the first service to register |
| `--port` | `-p` | 5090 | Kestrel HTTP/2 port the gRPC server listens on |

#### Adding Services

After creating the project, register additional backend services in `appsettings.json`:

```json
{
  "Services": {
    "OrderService": {
      "CosmosDbName": "orders-db",
      "CosmosEndPoint": "https://localhost:8081",
      "CosmosApiKey": "your-key-here"
    },
    "InventoryService": {
      "CosmosDbName": "inventory-db",
      "CosmosEndPoint": "https://localhost:8081",
      "CosmosApiKey": "your-key-here"
    }
  }
}
```

Each entry creates an `INostify` instance at startup. The `UnifiedGrpcEventRequestService` looks up the correct instance using the `service_name` field from the incoming gRPC request.

#### Enabling API Key Security

Set `Security:Mode` to `apikey` and provide a key:

```json
{
  "Security": {
    "Mode": "apikey",
    "ApiKey": "my-secret-api-key"
  }
}
```

Clients must then include the key as gRPC metadata:

```csharp
// Client-side: GrpcEventRequester passes AuthToken automatically
factory.WithGrpcEventRequestor(
    "https://grpc-gateway:5090",
    serviceName: "OrderService",
    authToken: "my-secret-api-key",
    p => p.orderId
);
```

The `ApiKeyInterceptor` validates the `x-api-key` metadata header on every incoming call and returns `Unauthenticated` if the key is missing or invalid.

#### Generated Project Structure

```
MyApp.Grpc/
├── MyApp.Grpc.csproj            # ASP.NET Core Web SDK + Grpc.AspNetCore + nostify
├── Program.cs                    # DI setup, service map, gRPC registration
├── appsettings.json              # Kestrel HTTP/2, service configs, security
├── Services/
│   └── UnifiedGrpcEventRequestService.cs  # Routes by service_name
├── Security/
│   └── ApiKeyInterceptor.cs      # Optional API key gRPC interceptor
└── Properties/
    └── launchSettings.json       # Development environment settings
```

#### Connecting Clients

Microservices fetch events from the gateway using `WithGrpcEventRequestor` with `serviceName` and optional `authToken`. Pass the API key and gateway address once in the constructor to avoid repeating them on every call:

```csharp
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit,
    INostify nostify,
    HttpClient? httpClient = null,
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify, projectionsToInit, httpClient, pointInTime,
        authToken: "my-secret-api-key",       // set once here
        grpcAddress: "https://grpc-gateway:5090"); // set once here

    factory.WithSameServiceIdSelectors(p => p.customerId);

    // Route through centralized gRPC gateway — no address or authToken needed per call
    factory.WithGrpcEventRequestor(
        "InventoryService",   // serviceName only; address comes from constructor
        p => p.warehouseId
    );

    factory.WithDependantGrpcEventRequestor(
        "ShippingService",    // serviceName only; address comes from constructor
        p => p.shippingProviderId
    );

    return await factory.GetEventsAsync();
}
```

If you need a different address for a specific call, use the explicit two-string overload (it always takes precedence over the constructor `grpcAddress`):

```csharp
// Explicit address + serviceName — constructor grpcAddress is ignored for this call
factory.WithGrpcEventRequestor(
    "https://other-gateway:5091",
    "SpecialService",
    p => p.specialId
);
```

If you need a different token for a specific call, pass `authToken` on that call and it will take precedence:

```csharp
factory.WithGrpcEventRequestor(
    "https://grpc-gateway:5090",
    serviceName: "SpecialService",
    authToken: "different-key",
    p => p.specialId
);
```

### Aggregate

An aggregate encapsulates the logic around the "C" or Command part of the CQRS pattern.

>An Aggregate is a cluster of associated objects that we treat as a unit for the purpose of data changes.
>-Eric Evans

For example a Purchase Requisition might have a `id`, `pr_number`,  and `lineItems` properties where `lineItems` is a `List<LineItem>` type.  The aggregate would be composed of multiple types of objects as well as simple types in this case, and the line items of the requisition would never be edited outside the context of their containing req.

In `nostify` all state changes coming from the UI are associated with an `EventType` (formerly `NostifyCommand`) and must be performed against an aggregate.  This is done by composing an `Event`, which is written to the event store.  This triggers the event getting pushed to the messaging system (Kafka) which the event handler subscribes to.  Once triggered the event  handler updates the current state container of the aggregate.

#### Rules

- All state changes must be applied to an aggregate, and not directly to a projection or to an entity within an aggregate.  
- Aggregates may only refer to other aggregates by id value.
- An aggregate must implement the `NostifyObject` abstract class and the `IAggregate` interface.
- All state changes must be applied through `NostifyObject.Apply(IEvent)`, either directly or via `ApplyAndPersistAsync<T>()`. That entry point routes to attribute-based `[ApplyEvents]` handlers first (prefer the `typeof(...)` form when available), then typed `Apply(SpecificEventType, IEvent)` overloads, and finally an overridden `Apply(EventType, IEvent)` catch-all. The current state projection of an aggregate is simply the sum of all events in the event store applied to a new instance of that aggregate object.
- In `nostify` only the changed properties should be included when creating an `Event`, best practice is to not send the entire aggregate.
- A service generally contains one or more aggregates.  A read-only service, such as for BI purposes might not.  Domain boundaries should be respected when grouping aggregates together in a service.  IE - grouping a `WorkOrder` aggregate in the same service as a `WorkOrderStatus` aggregate (which might be an aggregate if your application allows users to add and update them) might make sense, where as putting a `PurchaseRequest` and a `WorkOrder` in the same service might not.  This is an art not a science so do what makes sense to your application.  It is theoretically possible to completely abandon the microservice concept and group an entire application into a single service, but probably not a good idea for scalability and maintainability.

#### Create

A "base" aggregate is created when you use the dotnet cli to create a new `nostify` service

```powershell
dotnet new nostify -ag <Your_Aggregate_Name> -p <Port Number To Run on Locally>
```

If you are adding a new aggregate to an existing service, run the below cli command from the Aggregates directory.

```powershell
dotnet new nostifyAggregate -ag <Your_Aggregate_Name> -s <Name_Of_Service>
```

### Projection

A projection encapsulates the logic surrounding the "Q" or Query part of the CQRS pattern.

The current state of an aggregate is the sum of all the events for that aggregate in the event store.  However, querying the entire stream of events and applying them every time you want to send the current state of an aggregate to the user interface can be inefficient, even more so if you are trying to compose a DTO with properties from multiple aggregates across services.

The solution to this in `nostify` is the projection pattern.  A projection defines a set of properties from one or more aggregates and then stores the current state of those properties as updated by the event stream.  Every projection will have a "base" aggregate that will be the trigger to create a new persisted instance of the projection, and will define any necessary queries for getting data from external aggregates.  

#### Rules

- No command is ever performed on a projection, they are updated by subscribing to and handling events on their component aggregates.
- A projection will have a "base" aggregate and the `id` property of the projection will match the `id` property of the base aggregate. The base aggregate will be the aggregate that the create event is handled, creating a new instance of the projection in the container.
- A projection must implement `IProjection` and the `NostifyObject` class, usually by inheirting the base class of the root Aggregate. Most will also need to implement `IHasExternalData<P>`.
- For projections with data coming from aggregates external to the "base" aggregate, `IHasExternalData.GetExternalDataEvents()` method must be implemented to handle getting events from external sources to apply to the projection. The results of this method are used by the projection initialization process to update either the external data of a new single projection instance, or many projections when the container is initialized or data is imported.

#### Create

A projection must be added to an existing service.  Base aggregate must already exist. From the Projections directory:

```powershell
dotnet new nostifyProjection -ag <Base_Aggregate_Name> --projectionName <Projection_Name> --serviceName <Service_Name>
```

### Event

An `Event` captures a state change to the application. Generally, this is caused by the user issuing a command such as "save". When a command comes in from the front end to the endpoint, the http triggers a command handler function which validates the command, composes an `Event` and persists it to the event store. Note that while a `Command` is always an `Event`, an `Event` is not necessarily always a `Command`. It is possible for an `Event` to originate elsewhere, say from an IoT device for example.

Events implement the `IEvent` interface, which provides better abstraction and testability. The EventFactory returns `IEvent` instances for consistent usage throughout the framework.

In a typical scenario, the `Event` is created in the command handler using `EventFactory`, the `payload` is validated, and then saved to the event store. `EventFactory` accepts canonical `EventType` metadata only. The payload should contain only properties intentionally set by this event:

```C#
// Default behavior: validation enabled for a partial Create payload.
IEvent created = new EventFactory().Create<TestAggregate>(
    new Create_Test(),
    newId,
    new { name = "New test" });
await _nostify.PersistEventAsync(created);

// Disable validation only for an explicitly unvalidated workflow such as a
// controlled legacy import, not merely because a payload is partial.
IEvent imported = new EventFactory().NoValidate().Create<TestAggregate>(
    new Import_Test(),
    newId,
    importedPayload);
await _nostify.PersistEventAsync(imported);
```

`PersistEventAsync` is the single-item Cosmos write path. It does not accept retry options; configurable retry remains available on the bulk persistence APIs.

`EventFactory` also validates the complete serialized event message by default. `MaxMessageSize` defaults to `1_000_000` UTF-8 bytes, matching librdkafka's documented `message.max.bytes` default, and the event must be strictly smaller than that value. Configure a custom Kafka maximum with an additive `WithKafka` overload and use the same broker-neutral value when constructing a factory:

```C#
NostifyConfig config = NostifyFactory
    .WithCosmos(apiKey, dbName, endpoint)
    .WithKafka(kafkaUrl, kafkaUserName, kafkaPassword, 2, maxMessageSize: 750_000);
INostify nostify = config.Build();

var factory = new EventFactory
{
    MaxMessageSize = nostify.MaxMessageSize
};

// Opt in only when truncating payload strings is acceptable for this workflow.
IEvent bounded = factory.TruncatePayload().Create<TestAggregate>(
    new Import_Test(),
    newId,
    importedPayload);

// Existing Event instances can also be checked explicitly without truncation.
bounded.ValidateEventMessageSize(nostify.MaxMessageSize);
```

When the maximum is omitted, Nostify records `1_000_000` and leaves Kafka's `MessageMaxBytes` override unset so librdkafka applies its authoritative default; this also clears a stale explicit override when the legacy URL overload is called again on the same configuration. A supplied `ProducerConfig.MessageMaxBytes` must be positive. `ValidateEventMessageSize(...)` serializes the full event exactly as publishing does and counts UTF-8 bytes; equality fails. For payloads where truncation is explicitly acceptable, call `TruncatePayload()`. It recursively considers payload strings largest-first and continues across additional strings when required, without splitting Unicode scalar values, until the complete event retains more than 1,024 bytes of headroom. If their combined reduction is insufficient, creation throws without mutating the original payload. `NoValidate()` disables both payload and message-size validation.

When a command becomes an `Event` the text name of the command becomes the topic name published to Kafka, so for this example the event handler, `OnTestCreated` would subscribe to the `Create_Test` topic.

#### NostifyKafkaTriggerEvent

The `NostifyKafkaTriggerEvent` class is used to deserialize Kafka trigger inputs in Azure Functions event handlers:

```C#
public class NostifyKafkaTriggerEvent
{
    public int Offset { get; set; }
    public int Partition { get; set; }
    public string Topic { get; set; }
    public string Value { get; set; }  // JSON-serialized Event
    public string Key { get; set; }
    public string[] Headers { get; set; }

    // Convert to Event with optional filtering
    public Event? GetEvent(string? eventTypeFilter = null);
    public Event? GetEvent(IEnumerable<string> eventTypeFilters);
    
    // Convert to IEvent interface
    public IEvent? GetIEvent(string? eventTypeFilter = null);
    public IEvent? GetIEvent(IEnumerable<string> eventTypeFilters);
}
```

Example usage in an event handler:

```C#
[Function(nameof(OnTestCreated))]
public async Task OnTestCreated(
    [KafkaTrigger("%BrokerList%", "Create_Test", ConsumerGroup = "$Default")] string[] events)
{
    foreach (string evt in events)
    {
        NostifyKafkaTriggerEvent kafkaEvent = JsonConvert.DeserializeObject<NostifyKafkaTriggerEvent>(evt);
        Event? newEvent = kafkaEvent?.GetEvent();
        if (newEvent != null)
        {
            // Process the event
        }
    }
}
```

#### Payload Validation

Event payloads are validated by default when using `EventFactory`. This is done by placing `ValidationAttribute` attributes on aggregate properties. It ensures required properties are present and supplied values are valid for the specified event type. Only properties present on the current payload are validated, except for `[Required]` and matching `[RequiredFor(...)]` declarations. `[OnlyFor(...)]` rejects a supplied property for every event type outside its allowlist while allowing the property to be omitted. Partial Create and Update payloads remain valid without calling `NoValidate()`.

```C#
// EventFactory validates a partial payload by default.
IEvent updated = new EventFactory().Create<TestAggregate>(
    new Update_Test(),
    aggregateId,
    new { name = "Updated test" });
await _nostify.PersistEventAsync(updated);

// For events with no payload data (like delete operations).
IEvent deleted = new EventFactory().CreateNullPayloadEvent(new Delete_Test(), aggregateId);
await _nostify.PersistEventAsync(deleted);
```

Use `NoValidate()` only for an intentionally unvalidated workflow, such as a controlled legacy import. Do not use it merely to accept a partial command payload.

Most of the time, you will want to use `RequiredFor` instead of `Required` to mark a property as required for a specific event type or list of event types. `Required` is still a valid validation attribute, but it requires that property to be present and not null for every event type. Event names can be passed directly, or strongly associated with concrete `EventType` definitions through `typeof(...)`:

```C#
public class TestAggregate : NostifyObject, IAggregate
{
    [RequiredFor(typeof(Create_Test))]
    [OnlyFor(typeof(Create_Test))]
    public string Name { get; set; }
    
    [RequiredFor(typeof(Update_Test), typeof(Create_Test))]
    [OnlyFor(typeof(Update_Test), typeof(Create_Test))]
    public int Value { get; set; }
}
```

`RequiredFor` controls when a property must be present. `OnlyFor` controls when a supplied property is permitted. Combining them creates an event-specific property that is required for the listed events and invalid for every other event.

The package includes Roslyn diagnostic `NOSTIFY_EVENTTYPE_CHECK`. It reports a compile-time error when a `typeof(...)` argument passed to `RequiredFor`, `OnlyFor`, or `TogetherFor` does not derive from `EventType`. Runtime validation remains in place for reflection and dynamically constructed attributes.

#### CreateNullPayloadEvent Method

The `CreateNullPayloadEvent` method is specifically designed for operations that don't require payload data, such as delete operations or events that only need to record that an action occurred. This method:

- Automatically disables validation (since there's no meaningful payload to validate)
- Creates an event with an empty object as payload
- Is ideal for delete operations, status changes, or audit trail events

```C#
// Typical delete operation - no payload data needed
IEvent deleteEvent = new EventFactory().CreateNullPayloadEvent(new Delete_Test(), aggregateId);
await _nostify.PersistEventAsync(deleteEvent);

// With user and partition information
IEvent auditedDeleteEvent = new EventFactory().CreateNullPayloadEvent(
    new Delete_Test(), aggregateId, userId, partitionKey);
await _nostify.PersistEventAsync(auditedDeleteEvent);
```

### Command and EventType (Dispatch Options)

Historically, `nostify` used `NostifyCommand` as the dispatch primitive for events. In v5, `EventType` is the canonical metadata abstraction for event creation and dispatch.

> **Migration Note**: Existing serialized events and direct legacy event-construction paths can still hydrate obsolete `NostifyCommand` metadata, and `IEvent.command` remains an obsolete compatibility alias. `EventFactory` no longer has `NostifyCommand` overloads. New code must pass concrete `EventType` instances and read `IEvent.eventType`.

#### EventType Base Class


An `EventType` is functionally similar to the old `NostifyCommand` concept: it names the event, indicates whether it creates a new aggregate instance (`isNew`), and whether null payloads are allowed. The name still becomes the Kafka/Event Hubs topic.

#### Example: EventTypes for Test Aggregate

The templates use a separate concrete `EventType` subclass for each logical operation:

```C#
public sealed class Create_Test : EventType
{
    public Create_Test() : base("Create_Test", isNew: true) { }
}

public sealed class Update_Test : EventType
{
    public Update_Test() : base("Update_Test") { }
}

public sealed class Delete_Test : EventType
{
    public Delete_Test() : base("Delete_Test", isNew: false, allowNullPayload: true) { }
}

public sealed class BulkCreate_Test : EventType
{
    public BulkCreate_Test() : base("BulkCreate_Test", isNew: true) { }
}

public sealed class BulkUpdate_Test : EventType
{
    public BulkUpdate_Test() : base("BulkUpdate_Test") { }
}

public sealed class BulkDelete_Test : EventType
{
    public BulkDelete_Test() : base("BulkDelete_Test", isNew: false, allowNullPayload: true) { }
}

EventType createEventType = new Create_Test();
```

Each event type is represented by its own class (matching the pattern used in the aggregate templates). Concrete discoverable event types must expose a parameterless constructor. `NostifyFactory.Build<T>()` discovers topics from these definitions, while `eventType.name` is the sole persisted event-type identity used for dispatch and routing. Names use ordinal, case-sensitive identity, so `Create_Test` and `create_test` are distinct. Every exact name must identify at most one loaded concrete `EventType`; duplicate definitions are rejected.

JSON stores stable logical metadata (`name`, `isNew`, and `allowNullPayload`). Deserialization restores a unique concrete definition by exact name and uses its canonical metadata; unknown names retain serialized metadata through the legacy compatibility adapter.

`NostifyCommand` is retained only for legacy envelope and serialization compatibility. It is not accepted by `EventFactory`; migrate authoring code to concrete `EventType` instances.

#### Attribute-Based Dispatch (Preferred Pattern)

The preferred dispatch model for aggregates and projections is to use the [`ApplyEventsAttribute`](src/Attributes/ApplyEventsAttribute.cs) on strongly-typed handler methods. This removes manual `switch`/`if` chaining and centralizes dispatch mapping.

**Aggregate Example Using Attribute Dispatch (Type-Based Mapping):**

```C#
public class Test : NostifyObject, IAggregate
{
    public bool isDeleted { get; set; } = false;
    public static string aggregateType => "Test";
    public static string currentStateContainerName => "Test";

    // Resolve these definitions once, then cache handlers by their logical names.
    [ApplyEvents(typeof(Create_Test), typeof(Update_Test))]
    private void OnTestCreatedOrUpdated(IEvent eventToApply)
    {
        this.UpdateProperties<Test>(eventToApply.payload);
    }

    [ApplyEvents(typeof(Delete_Test))]
    private void OnTestDeleted(IEvent eventToApply)
    {
        this.isDeleted = true;
    }
}
```

**Aggregate or Projection Example Using Attribute Dispatch (String-Based Mapping, Alternative):**

```C#
public class TestByName : NostifyObject, IAggregate
{
    public bool isDeleted { get; set; } = false;
    public static string aggregateType => "Test";
    public static string currentStateContainerName => "Test";

    // Map by exact EventType.name values using ordinal, case-sensitive identity.
    // This is especially useful for projection events coming from a different service when the
    // other service's concrete EventType CLR types are not referenced locally.
    [ApplyEvents("Create_Test", "Update_Test")]
    private void OnTestCreatedOrUpdated(IEvent eventToApply)
    {
        this.UpdateProperties<TestByName>(eventToApply.payload);
    }

    [ApplyEvents("Delete_Test")]
    private void OnTestDeleted(IEvent eventToApply)
    {
        this.isDeleted = true;
    }
}
```

Across these patterns:

- `NostifyObject.Apply(IEvent)` is the framework entry point. It checks attribute-based `[ApplyEvents]` handlers first, then falls back to typed overload dispatch.
- If no attribute-based handler exists for an event, the framework calls `Apply((dynamic)eventToApply.eventType, eventToApply)`, so any matching `Apply(SpecificEventType, IEvent)` overload is preferred and `Apply(EventType, IEvent)` is the final catch-all.
- `Apply(EventType, IEvent)` is `protected virtual` in `NostifyObject`. Override it when you want custom catch-all behavior; if all events are handled by attributes, you can omit it entirely.
- Individual handler methods are decorated with `[ApplyEvents]` and accept `IEvent` to perform updates. Prefer the `typeof(...)` form when the concrete `EventType` class is available; both forms produce the same name-keyed cache.
- Because attribute dispatch uses only the logical name, a type-declared handler also processes a legacy command-only event carrying the exact same name.

> **Dispatch rules:**
> - `[ApplyEvents]` handlers can have any method name; the framework matches them by attribute metadata, not by method name.
> - Each handler must return `void` and accept exactly one `IEvent` parameter.
> - If both an attribute handler and a typed `Apply(SpecificEventType, IEvent)` overload could handle the same event, the attribute handler wins because attribute dispatch runs first.
> - A single exact logical name can map to only one `[ApplyEvents]` handler on a concrete class, regardless of whether declarations use types or strings. Duplicate mappings throw `InvalidOperationException` when the handler cache is built.
> - Name matching is ordinal and case-sensitive. Names that differ only by case are separate mappings.

#### Projection Example Using Attribute Dispatch

```C#
public class TestWithStatus : NostifyObject, IProjection, IHasExternalData<TestWithStatus>
{
    public static string containerName => "TestWithStatus";

    //Test properties
    public string testName { get; set; }
    public Guid? statusId { get; set; }
    public Guid? testTypeId { get; set; }

    //Status properties
    public string? statusName { get; set; }
    public string? statusCategory { get; set; }

    //Test Type properties
    public string? testType { get; set; }

    [ApplyEvents(typeof(Create_Test), typeof(Update_Test))]
    private void OnTestCreatedOrUpdated(IEvent eventToApply)
    {
        this.UpdateProperties<TestWithStatus>(eventToApply.payload);
    }

    [ApplyEvents(typeof(Create_Status), typeof(Update_Status))]
    private void OnStatusCreatedOrUpdated(IEvent eventToApply)
    {
        var propMap = new Dictionary<string, string>
        {
            { "name", "statusName" },
            { "category", "statusCategory" }
        };

        this.UpdateProperties<TestWithStatus>(eventToApply.payload, propMap, strict: true);
    }

    [ApplyEvents(typeof(Delete_Test))]
    private void OnTestDeleted(IEvent eventToApply)
    {
        this.isDeleted = true;
    }

}
```

#### EventType Dynamic Dispatch Pattern (Advanced)

In some scenarios you may want full control over dispatch using typed `EventType` overloads without attribute decoration — for example when micro-optimizing hot paths or when you prefer explicit per-type methods. The framework calls `Apply((dynamic)eventToApply.eventType, eventToApply)` as a fallback, which C# resolves at runtime to the most specific matching overload. Name-only deserialization preserves this behavior when an exact name uniquely resolves to a loaded concrete definition; unknown names use the compatibility adapter and reach the `Apply(EventType, IEvent)` catch-all.

```C#
public class Test : NostifyObject, IAggregate
{
    public bool isDeleted { get; set; } = false;
    public static string aggregateType => "Test";
    public static string currentStateContainerName => "Test";

    // Specific overloads per event type — resolved automatically via C# dynamic dispatch.
    protected void Apply(Create_Test eventType, IEvent eventToApply)
    {
        this.UpdateProperties<Test>(eventToApply.payload);
    }

    protected void Apply(Update_Test eventType, IEvent eventToApply)
    {
        this.UpdateProperties<Test>(eventToApply.payload);
    }

    protected void Apply(Delete_Test eventType, IEvent eventToApply)
    {
        this.isDeleted = true;
    }

    // Optional catch-all: called only when no specific overload matches.
    protected override void Apply(EventType eventType, IEvent eventToApply)
    {
        base.Apply(eventType, eventToApply);
    }
}
```

> **Guidance**: Prefer `[ApplyEvents(typeof(...))]` for most aggregates and projections — it is clearer, easier to maintain, and backed by the handler cache for performance. Use string-based `[ApplyEvents("...")]` mappings when you cannot reference the concrete `EventType` class directly, such as projection handlers that consume events from another service, and use typed overload dispatch when you need explicit control or maximum performance.

> **Interop**: Legacy event envelopes that contain `command` metadata remain readable and dispatch by their exact logical name, so stored Cosmos DB events do not need to be reloaded. `eventToApply.command` and `NostifyCommand` are obsolete compatibility surfaces, while `eventToApply.eventType` is canonical. This compatibility does not include `EventFactory` overloads; new event creation must use `EventType`.

### Saga

The `Saga` pattern allows you to create multi-step, long lived transactions across multiple services and define rollback actions in case of failure to maintain data consistency. `nostify` does not require a particular method of implementation but provides a class structure and some basic functions to support implementing `Saga` orchestration.

Stored Saga documents are migration-compatible with the EventType architecture. Command-only `stepEvent` and `rollbackEvent` envelopes hydrate as valid `IEvent` instances and can be persisted during forward execution or compensation without rewriting the stored Saga first. Mixed documents are also supported: known modern `eventType` names restore canonical concrete definitions, while unknown names and legacy `command` metadata retain their logical names and flags through the compatibility adapter. This guarantee covers stored JSON and source compatibility for the obsolete `ErrorCommand` shim; it does not provide binary compatibility for previously compiled consumers.

## Core Interfaces

The following interfaces define the core contracts for nostify objects:

### IAggregate

```C#
public interface IAggregate : IUniquelyIdentifiable
{
    public bool isDeleted { get; set; }
    public static abstract string aggregateType { get; }
    public static abstract string currentStateContainerName { get; }
}
```

### IProjection

```C#
public interface IProjection
{
    public bool initialized { get; set; }
    public static abstract string containerName { get; }
}
```

### IApplyable

```C#
public interface IApplyable
{
    public abstract void Apply(IEvent eventToApply);
}
```

### ITenantFilterable

```C#
public interface ITenantFilterable
{
    public Guid tenantId { get; set; }
}
```

### IUniquelyIdentifiable

```C#
public interface IUniquelyIdentifiable
{
    public Guid id { get; set; }
}
```

### NostifyObject (Base Class)

```C#
public abstract class NostifyObject : ITenantFilterable, IUniquelyIdentifiable, IApplyable
{
    public int ttl { get; set; }      // Time to live, -1 = never expire
    public Guid tenantId { get; set; }
    public Guid id { get; set; }
    
    public void Apply(IEvent eventToApply);
    protected virtual void Apply(EventType eventType, IEvent eventToApply);
    
    // Update properties from event payload (automatic property matching)
    public void UpdateProperties<T>(object payload) where T : NostifyObject;
    
    // Update properties with explicit mapping dictionary
    public void UpdateProperties<T>(object payload, Dictionary<string, string> propertyPairs, bool strict = false)
        where T : NostifyObject;
    
    // Update properties with conditional ID matching (see PropertyCheck section)
    public void UpdateProperties<T>(Guid eventAggregateRootId, object payload, List<PropertyCheck> propertyCheckValues)
        where T : NostifyObject;
    
    // Update single property
    public void UpdateProperty<T>(string propertyToSet, string propertyToGetValueFrom, object payload,
        List<PropertyInfo> thisNostifyObjectProps = null) where T : NostifyObject;
}
```

## Setup

The template will use dependency injection to add a singleton instance of the Nostify class and adds HttpClient by default. You may need to edit these to match your configuration:

```C#

public class Program
{

  private static void Main(string[] args)
  {
    var host = new HostBuilder()
    .ConfigureFunctionsWorkerDefaults(builder =>
    {
        builder.UseNostifyDefaultJson();
    })
    .ConfigureServices((context, services) =>
    {
      services.AddHttpClient();

      var config = context.Configuration;

      //Note: This is the api key for the cosmos emulator by default
      string apiKey = config.GetValue<string>("CosmosApiKey");
      string dbName = config.GetValue<string>("CosmosDbName");
      string endPoint = config.GetValue<string>("CosmosEndPoint");
      string kafka = config.GetValue<string>("BrokerList");
      bool autoCreateContainers = config.GetValue<bool>("AutoCreateContainers");
      int defaultThroughput = config.GetValue<int>("DefaultContainerThroughput");
      var httpClientFactory = services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>();
      var logger = services.BuildServiceProvider().GetRequiredService<ILoggerFactory>().CreateLogger("nostify");

      var nostify = NostifyFactory.WithCosmos(
                                cosmosApiKey: apiKey,
                                cosmosDbName: dbName,
                                cosmosEndpointUri: endPoint,
                                createContainers: autoCreateContainers,
                                containerThroughput: defaultThroughput,
                                useGatewayConnection: false)
                            .WithKafka(kafka)
                            .WithHttp(httpClientFactory)
                            .WithLogger(logger)
                            .Build<InventoryItem>(verbose: true); //Where T is the base aggregate of the service

      services.AddSingleton<INostify>(nostify);

      services.AddLogging();
    })
    .Build();
    
    host.Run();
  }
}
```

`UseNostifyDefaultConfiguredNewtonsoftJson()` configures the Azure Functions worker to use nostify's default Newtonsoft.Json settings. `UseNostifyDefaultJson()` is the shorter wrapper that applies the same configuration and is what the `nostify` template uses. An experimental `UseNostifySystemTextJson()` helper is also available for evaluating a `System.Text.Json`-based worker serializer with nostify-compatible defaults.

Kafka/Event Hubs configuration is optional when an application only needs Cosmos-backed behavior. In that case, omit both `WithKafka()` and `WithEventHubs()`; `Build()` and `Build<T>()` will create a Cosmos-only instance, and `Build<T>()` will skip topic discovery and creation. Calling a Kafka-dependent API such as `PublishEventAsync()`, `KafkaProducer`, `CreateKafkaConsumer()`, or `GetOrCreateKafkaConsumer()` without messaging configuration throws an actionable `NostifyException`.

#### Using Azure Event Hubs

Azure Event Hubs can be used instead of Kafka for event messaging. Simply use `WithEventHubs()` instead of `WithKafka()` and provide an Event Hubs connection string:

```csharp
var eventHubsConnectionString = config.GetValue<string>("EventHubsConnectionString");

var nostify = NostifyFactory.WithCosmos(
                            cosmosApiKey: apiKey,
                            cosmosDbName: dbName,
                            cosmosEndpointUri: endPoint,
                            createContainers: autoCreateContainers,
                            containerThroughput: defaultThroughput,
                            useGatewayConnection: useGatewayConnection)
                        .WithEventHubs(eventHubsConnectionString)
                        .WithHttp(httpClientFactory)
                        .Build<InventoryItem>(verboseNostifyBuild);
```

The Event Hubs connection string should be in the format:
```
Endpoint=sb://<namespace>.servicebus.windows.net/;SharedAccessKeyName=<keyname>;SharedAccessKey=<key>
```

Event Hubs uses the Kafka protocol internally, so the same Event handlers and publishing mechanisms work seamlessly.

##### Auto-Creating Event Hubs (Topics)

When using `Build<T>()`, the framework can automatically create Event Hubs (topics) for all your commands. For Event Hubs, you need to provide Azure credentials:

```csharp
var nostify = NostifyFactory
    .WithCosmos(apiKey, dbName, endPoint, autoCreateContainers, defaultThroughput)
    .WithEventHubs(eventHubsConnectionString)
    .WithEventHubsManagement(
        subscriptionId: azureSubscriptionId,
        resourceGroup: azureResourceGroup,
        tenantId: azureTenantId,
        clientId: azureClientId,
        clientSecret: azureClientSecret)
    .WithHttp(httpClientFactory)
    .Build<InventoryItem>(verbose: true);
```

The Azure credentials (Service Principal) require the following permissions:
- **Azure Event Hubs Data Owner** role on the Event Hubs namespace

If you don't provide Azure credentials with `WithEventHubsManagement()`, the `Build<T>()` method will skip auto-creation and you'll need to create Event Hubs manually via:
- Azure Portal
- Azure CLI
- ARM templates
- Terraform or other IaC tools

For Kafka, topic auto-creation works without additional configuration as it uses the Kafka AdminClient.

In addition to command topics, `Build<T>()` can optionally auto-create `{aggregateType}_EventRequest` topics for every `IAggregate` found in the assembly. To enable this, include `.WithAsyncEventRequest()` in the fluent chain:

```csharp
var nostify = NostifyFactory
    .WithCosmos(apiKey, dbName, endPoint, autoCreateContainers, defaultThroughput)
    .WithKafka(kafka)
    .WithAsyncEventRequest()   // opt-in: creates _EventRequest topics
    .WithHttp(httpClientFactory)
    .WithLogger(logger)
    .Build<InventoryItem>(verbose: true);
```

Without `.WithAsyncEventRequest()`, no `_EventRequest` topics are created. These topics are used by the async event request/response feature (`AsyncEventRequester<T>` / `ExternalDataEventFactory`) for cross-service Kafka-based event retrieval. See [Projection Initialization and External Data](#projection-initialization-and-external-data) for details.

By default, the template will contain the single Aggregate specified. In the Aggregates folder you will find the Aggregate and its base class already stubbed out. The `UpdateProperties<T>()` method will update any properties of the Aggregate with the value of the Event payload with the same property name. Note that `UpdateProperties<T>()` uses reflection, so extremely high performance may require writing code to directly handle the updates for your Aggregate's specific properties.

There are two patterns for implementing `Apply` in an aggregate. The **attribute-based pattern** is preferred:

```C#
// Preferred: attribute-based dispatch
public class Test : NostifyObject, IAggregate
{
    public Test() { }

    public bool isDeleted { get; set; } = false;

    public static string aggregateType => "Test";
    public static string currentStateContainerName => "Test";

    [ApplyEvents(typeof(Create_Test), typeof(Update_Test))]
    private void OnTestCreatedOrUpdated(IEvent eventToApply)
    {
        this.UpdateProperties<Test>(eventToApply.payload);
    }

    [ApplyEvents(typeof(Delete_Test))]
    private void OnTestDeleted(IEvent eventToApply)
    {
        this.isDeleted = true;
    }

}
```

Alternatively, the **typed overload pattern** skips attributes and relies on C# dynamic dispatch. The framework calls `Apply((dynamic)eventToApply.eventType, eventToApply)`, which resolves to the specific overload at runtime:

```C#
// Alternative: typed overload dispatch (matches template-generated code style)
public class Test : NostifyObject, IAggregate
{
    public Test() { }

    public bool isDeleted { get; set; } = false;

    public static string aggregateType => "Test";
    public static string currentStateContainerName => "Test";

    protected void Apply(Create_Test eventType, IEvent eventToApply)
    {
        this.UpdateProperties<Test>(eventToApply.payload);
    }

    protected void Apply(Update_Test eventType, IEvent eventToApply)
    {
        this.UpdateProperties<Test>(eventToApply.payload);
    }

    protected void Apply(Delete_Test eventType, IEvent eventToApply)
    {
        this.isDeleted = true;
    }

    // Optional catch-all: called when no specific overload matches.
    protected override void Apply(EventType eventType, IEvent eventToApply)
    {
        base.Apply(eventType, eventToApply);
    }
}
```

## Basic Tasks

### Initializing Current State Container

The template will include a basic method to create, or recreate the current state container. It might become necesseary to recreate a container if a bug was introduced that corrupted the data, for instance. For the current state of an Aggreate, it is simple to recreate the container from the event stream. You will find the function to do so under Admin.

### Querying

There is a Queries folder to contain the queries for the Aggregate. Three basic queries are created when you spin up the template: Get Single `GET <AggreateType>/{aggregateId}`, Get All `GET <AggregateType>` (note: if this will return large amounts of data you may want to refactor the default query), and Rehydrate `GET Rehydrate<AggregateType>/{aggregateId}/{datetime?}` which returns the current state of the Aggregate directly from the event stream to the specified datetime.

To do your own query, simply add a new Azure Function per query, inject `HttpClient` and `INostify`, grab the container you want to query, and run a query with `GetItemLinqQueryable<T>()` using Linq syntax. Below is an example of the basic get single instance query included in the template generation.

```C#
public  class  GetTest
{
  private  readonly  HttpClient  _client;
  private  readonly  INostify  _nostify;

  public  GetTest(HttpClient  httpClient, INostify  nostify)
  {
    this._client = httpClient;
    this._nostify = nostify;
  }    

  [Function(nameof(GetTest))]
  public  async  Task<IActionResult> Run(
  [HttpTrigger("get", Route = "Test/{aggregateId:guid}")] HttpRequestData  req,
  Guid  aggregateId,
  ILogger  log)
  {
    Container  currentStateContainer = await  _nostify.GetCurrentStateContainerAsync<Test>();

    Test  retObj = await  currentStateContainer
                          .GetItemLinqQueryable<Test>()
                          .Where(x => x.id == aggregateId)
                          .FirstOrDefaultAsync();

    return  new  OkObjectResult(retObj);
  }
}
```

### Create New Aggregate

> **Payload rule for developers and AI coding agents:** Construct Create and Update event payloads as change sets. Send only the aggregate properties that the current event intentionally sets. Do not serialize a complete UI model, cached aggregate, or default-valued DTO into an event payload. Omission means “this event does not set this property”; an explicit `null`, `false`, `0`, or empty value means “set this property to that value.”

One of the "out of the box" commands handled by `nostify` is the `Create_Aggregate` command.  The template logic flow is:

- Create command is inbound via http post from user interface. Typically this would indicate the user saved a new record.
- The POST body should contain only the properties this Create event intentionally initializes. `HandlePostAsync<T>()` generates the aggregate `id` and adds the configured partition-key property, so the UI should not construct a complete aggregate merely to call the handler.
- The aggregate's event application logic—typically an `[ApplyEvents(typeof(Create_<Aggregate>))]` handler or typed `Apply(Create_<Aggregate>, IEvent)` overload—can call `UpdateProperties<T>()` to apply only matching payload properties. Omitted properties retain their aggregate defaults. Unknown payload properties fail the default `EventFactory` validation rather than being silently accepted.
- Add `[Required]` only when a property must be present for every validated event. Prefer `[RequiredFor("Create_<Aggregate>")]` when it is required specifically by Create. Validation does not require unrelated optional aggregate properties to be included.
- The command handler creates an `Event` and persists it to the event store.  Note that the command registered must indicate a new record is being created by setting the `isNew` parameter to true:
`public static readonly TestCommand Create = new TestCommand("Create_Test", true);`
- The event publisher function is triggered by an event being written to the event store and publishes the event to Kafka.
- The create handler that is subscribed to the event will be triggered and update the projection containing the current state for the aggregate.

Other projections added will need to contain their own logic for handling the create event.  The event handler for update naming convention is: `On<AggregateName>Created`.  For example: "OnTestCreated".

### Update Aggregate

Updating the aggregate and its base current state projection is also handled by the templates. The template logic flow is:

- Update command comes in via HTTP PATCH from the user interface. Typically this indicates that a user saved changes to an existing record.
- The aggregate ID can come from the route binding or the payload. Prefer the route ID and keep the body focused on changed domain properties.
- **The UI should send only properties changed by this operation.** For example, changing a name should send `{ "name": "New name" }`, not a fully populated aggregate containing stale values or language-default values for untouched fields.
- The default event handler queries the current-state container, applies the event, and saves the result through `ApplyAndPersistAsync<T>()`.
- Event application—typically an `[ApplyEvents(typeof(Update_<Aggregate>))]` handler or typed `Apply(Update_<Aggregate>, IEvent)` overload—can call `UpdateProperties<T>()`. It updates properties present in the payload and leaves omitted properties unchanged. Explicit values, including `null`, `false`, `0`, and empty collections or strings, are intentional updates and are applied subject to validation.
- Default `EventFactory` validation rejects unknown properties and validates supplied values. `[Required]` and matching `[RequiredFor(...)]` declarations can still require fields for a particular event type; do not disable validation merely to permit an ordinary partial update.
- There may be more than one event to subscribe to to update an aggregate if you implement a more complex object. For instance, if you have a property of `List<T>` you may have another command that is issued from the UI that does an HTTP PUT to replace objects in the list.

The function handling the update event naming convention is: `On<AggregateName>Updated`, for example: "OnTestUpdated".

### Delete Aggregate

Deleting an aggregate by default does not actually remove it from the current state container, it simple sets the `isDeleted` property to true.  Template logic flow is:

- Delete command comes in via http delete from user interface.  This indicates the user chose to delete an existing record.
- Url must contain a guid that matches the `id` property of the aggregate instance to mark as deleted.
- The command handler creates an `Event` and persists it to the event store.
- The `Event` is published to Kafka and then the event handler function applies the `Event` to the current state, which sets the `isDeleted` property to true.
- Queries to the current state container should take into account that it may contain deleted aggregates.

### Create New Projection Container

Note: for the following `Projection` examples we will be using the following projection `TestWithStatus` as an example:

```C#
public class TestWithStatus : NostifyObject, IProjection, IHasExternalData<TestWithStatus>
{
  public TestWithStatus()
  {

  }

  public static string containerName => "TestWithStatus";
  
  //Test properites
  public string testName { get; set; }
  public Guid? statusId { get; set; }
  public Guid? testTypeId { get; set; }

  //Status properties
  public string? statusName { get; set; }
  public string? statusCategory { get; set; }

  //Test Type properties
  public string? testType { get; set; }


  // Preferred: attribute-based dispatch. Each method handles one or more event types.
  [ApplyEvents(typeof(Create_Test), typeof(Update_Test))]
  private void OnTestCreatedOrUpdated(IEvent eventToApply)
  {
      this.UpdateProperties<TestWithStatus>(eventToApply.payload);
  }

  [ApplyEvents(typeof(Create_Status), typeof(Update_Status))]
  private void OnStatusCreatedOrUpdated(IEvent eventToApply)
  {
      //If property names don't match up or there are duplicates, you can map them using a simple Dictionary
      var propMap = new Dictionary<string, string> {
          {"name","statusName"},
          {"category","statusCategory"}
      };
      this.UpdateProperties<TestWithStatus>(eventToApply.payload, propMap, true);
  }

  [ApplyEvents(typeof(Delete_Test))]
  private void OnTestDeleted(IEvent eventToApply)
  {
      this.isDeleted = true;
  }

  /* Alternative: typed overload pattern (no attributes, C# dynamic dispatch)
  protected void Apply(Create_Test eventType, IEvent eventToApply)
      => this.UpdateProperties<TestWithStatus>(eventToApply.payload);

  protected void Apply(Update_Test eventType, IEvent eventToApply)
      => this.UpdateProperties<TestWithStatus>(eventToApply.payload);

  protected void Apply(Create_Status eventType, IEvent eventToApply)
  {
      var propMap = new Dictionary<string, string> { {"name","statusName"}, {"category","statusCategory"} };
      this.UpdateProperties<TestWithStatus>(eventToApply.payload, propMap, true);
  }

  protected void Apply(Update_Status eventType, IEvent eventToApply)
  {
      var propMap = new Dictionary<string, string> { {"name","statusName"}, {"category","statusCategory"} };
      this.UpdateProperties<TestWithStatus>(eventToApply.payload, propMap, true);
  }

  protected void Apply(Delete_Test eventType, IEvent eventToApply)
      => this.isDeleted = true;

  // Optional catch-all: override only if you want custom behavior for unknown event types.
  */

  public class StatusName
  {
      public Guid id { get; set; }
      public string statusName { get; set; }
  }

  public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(List<TestWithStatus> projectionsToInit, INostify nostify, HttpClient httpClient = null, DateTime? pointInTime = null)
  {
    // RECOMMENDED: Use ExternalDataEventFactory for cleaner, more maintainable code
    var factory = new ExternalDataEventFactory<TestWithStatus>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // Get events from same service for related aggregates
    factory.WithSameServiceIdSelectors(p => p.testStatusId);

    // Get events from external services (if httpClient provided)
    if (httpClient != null)
    {
      factory.WithEventRequestor(
          $"{Environment.GetEnvironmentVariable("LocationServiceUrl")}/api/EventRequest", 
          p => p.locationId);
      factory.WithEventRequestor(
          $"{Environment.GetEnvironmentVariable("StatusServiceUrl")}/api/EventRequest", 
          p => p.statusId);
    }

    return await factory.GetEventsAsync();

    /* ALTERNATIVE: Legacy approach using ExternalDataEvent directly
    Container sameServiceEventStore = await nostify.GetEventStoreContainerAsync();
    List<ExternalDataEvent> externalDataEvents = await ExternalDataEvent.GetEventsAsync<TestWithStatus>(sameServiceEventStore, 
        projectionsToInit, 
        p => p.testStatusId);

    if (httpClient != null)
    {
      var multiServiceEvents = await ExternalDataEvent.GetMultiServiceEventsAsync(
        httpClient, 
        projectionsToInit,
        pointInTime,
        new EventRequester<TestWithStatus>(
          $"{Environment.GetEnvironmentVariable("LocationServiceUrl")}/api/EventRequest", 
          p => p.locationId),
        new EventRequester<TestWithStatus>(
          $"{Environment.GetEnvironmentVariable("StatusServiceUrl")}/api/EventRequest", 
          p => p.statusId)
      );
      externalDataEvents.AddRange(multiServiceEvents);
    }
    return externalDataEvents;
    */
  }

}
```

Note the `GetExternalDataEventsAsync()` method. You must implement this such that it returns a `List<ExternalDataEvent>`. 

**RECOMMENDED APPROACH: Use `ExternalDataEventFactory`** - This fluent builder provides a clean, maintainable way to gather events from multiple sources (same service, external services, and dependent IDs). See [ExternalDataEventFactory (Recommended)](#externaldataeventfactory-recommended) for comprehensive documentation.

The example above shows both approaches:
- **Primary (Recommended)**: `ExternalDataEventFactory` with fluent API for cleaner code
- **Alternative (Legacy)**: Direct `ExternalDataEvent` method calls (shown in comments)

`ExternalDataEvent` contains a `Guid` property that points at the "base" aggregate `id` value, and a `List<Event>` property which are all of the events external to the base aggregate that need to be applied to get the projection to the current state (or point in time state if desired).

#### Multi-Service Event Querying

**Note:** While you can use `GetMultiServiceEventsAsync` directly, the recommended approach is to use [`ExternalDataEventFactory`](#externaldataeventfactory-recommended) which provides a cleaner fluent API built on top of these methods.

For efficient parallel querying of multiple external services, use the `GetMultiServiceEventsAsync` method with `EventRequester` objects:

```csharp
// Query all services in parallel - EventRequester constructors passed directly as parameters
var events = await ExternalDataEvent.GetMultiServiceEventsAsync(
    httpClient, 
    projections,
    pointInTime,
    new EventRequester<YourProjection>(
        "https://service1.com/api/EventRequest", 
        p => p.service1Id),
    new EventRequester<YourProjection>(
        "https://service2.com/api/EventRequest", 
        p => p.service2Id, p => p.alternateService2Id) // Multiple foreign ID selectors
);
```

**Benefits of GetMultiServiceEventsAsync:**
- **Parallel Execution**: All external service calls execute simultaneously instead of sequentially
- **Better Performance**: Significantly faster when querying multiple services
- **Simplified Code**: Single method call instead of multiple GetEventsAsync calls
- **Point-in-Time Support**: DateTime parameter is automatically formatted as an ISO path parameter (`/2024-01-15T10:30:00.0000000Z`)

#### EventRequester Configuration

The `EventRequester<T>` class supports multiple foreign ID selectors for complex projection relationships:

```csharp
// Single foreign ID selector
new EventRequester<TestProjection>(url, p => p.foreignId)

// Multiple foreign ID selectors (query events for any matching ID)  
new EventRequester<TestProjection>(url, p => p.primaryId, p => p.secondaryId, p => p.fallbackId)

// List foreign ID selectors (convenient params syntax)
new EventRequester<TestProjection>(url, p => p.listOfIds, p => p.anotherListOfIds)

// Non-nullable function parameter constructors (for stricter type checking)
new EventRequester<TestProjection>(url, new Func<TestProjection, Guid>[] { p => p.requiredId })
new EventRequester<TestProjection>(url, new Func<TestProjection, List<Guid>>[] { p => p.requiredListOfIds })
new EventRequester<TestProjection>(url, 
    new Func<TestProjection, Guid>[] { p => p.requiredId },
    new Func<TestProjection, List<Guid>>[] { p => p.requiredListOfIds })
```

#### Mixed Constructor for Complex Relationships

For projections that have both individual foreign keys and collections of foreign keys, use the mixed constructor:

```csharp
// Example base class (shared by aggregate and projection)
public class ExampleAggregateBase : NostifyObject
{
    public Guid exampleTypeId { get; set; } // Same service foriegn key
    public Guid? primarySiteId { get; set; }      // Single foreign key
    public Guid? ownerId { get; set; }      // Single foreign key
    public List<Guid?> vehicleIds { get; set; }   // Collection of foreign keys
    public List<Guid?> departmentIds { get; set; } // Collection of foreign keys
}
// Example projection 
public class ExampleProjection : ExampleAggregateBase, IProjection, IHasExternalData<ExampleProjection>
{
    public ExampleProjection()
    {

    }

    public static string containerName => "ExampleProjection";

    public bool initialized { get; set; } = false;

    public bool isDeleted { get; set; }

    public string exampleTypeName { get; set; }
    public string primarySiteName { get; set; }
    public string ownerName { get; set; }
    public List<Vehicle> vehicles { get; set; }
    public List<Department> departments { get; set; }

    // Optional catch-all for unknown event types.
    // Add [ApplyEvents]-decorated methods or typed overloads here to handle known events.
    protected override void Apply(EventType eventType, IEvent eventToApply)
    {
        // Logic to apply events goes here
    }

    public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(List<FullScheduleItem> projectionsToInit, INostify nostify, HttpClient? httpClient = null, DateTime? pointInTime = null)
    {
        // If data exists within this service, even if a different container, use the container to get the data
        Container sameServiceEventStore = await nostify.GetEventStoreContainerAsync();
        
        //Use GetEventsAsync to get events from the same service, the selectors are a parameter list of the properties that are used to filter the events
        List<ExternalDataEvent> externalDataEvents = await ExternalDataEvent.GetEventsAsync(sameServiceEventStore, 
            projectionsToInit, 
            p => p.exampleTypeId);

        // Get external data necessary to initialize projections here
        // To access data in other services, use httpClient and the EventRequest endpoint
        if (httpClient != null)
        {
            // Mixed constructor combining single and list selectors
            var eventRequester = new EventRequester<ComplexProjection>(
                url: "https://api.example.com/events",
                singleIdSelectors: new Func<ComplexProjection, Guid?>[] {
                    p => p.primarySiteId,     // Single ID selector
                    p => p.ownerId            // Another single ID selector
                },
                listIdSelectors: new Func<ComplexProjection, List<Guid?>>[] {
                    p => p.vehicleIds,        // List ID selector - gets all related IDs
                    p => p.departmentIds      // Another list ID selector - gets all department IDs
                }
            );

            // Use with GetMultiServiceEventsAsync
            var events = await ExternalDataEvent.GetMultiServiceEventsAsync(
                httpClient,
                projections,
                DateTime.Now, // Point in time (optional)
                eventRequester
            );
            externalDataEvents.AddRange(events);
        }
        
        return externalDataEvents;
    }

}


```

**Benefits of Mixed Constructor:**
- **Flexibility**: Mix both single and list selectors in the same EventRequester
- **Clean API**: No need to manually flatten lists before creating the EventRequester
- **Backward Compatibility**: Existing code continues to work unchanged
- **Type Safety**: All selectors are strongly typed and validated at compile time

#### Non-Nullable Constructor Support

For scenarios requiring stricter null handling, use the non-nullable constructor overloads:

```csharp
// Non-nullable single ID selectors
var singleRequester = new EventRequester<TestProjection>(
    url: "https://api.example.com/events",
    new Func<TestProjection, Guid>[] { p => p.requiredId, p => p.primaryId }
);

// Non-nullable list ID selectors  
var listRequester = new EventRequester<TestProjection>(
    url: "https://api.example.com/events",
    new Func<TestProjection, List<Guid>>[] { p => p.requiredIds, p => p.relatedIds }
);

// Mixed non-nullable constructor
var mixedRequester = new EventRequester<TestProjection>(
    url: "https://api.example.com/events",
    singleIdSelectors: new Func<TestProjection, Guid>[] { p => p.requiredId },
    listIdSelectors: new Func<TestProjection, List<Guid>>[] { p => p.requiredIds }
);
```

**Benefits of Non-Nullable Constructors:**
- **Stricter Type Checking**: Ensures function parameters cannot return null
- **Better Intent**: Clearly indicates required non-nullable ID fields
- **Runtime Safety**: Reduces null reference exceptions in ID processing
- **API Consistency**: Provides both nullable and non-nullable options for all scenarios

#### Single Service Event Querying

**Note:** While you can use `GetEventsAsync` directly, the recommended approach is to use [`ExternalDataEventFactory`](#externaldataeventfactory-recommended) which provides a cleaner fluent API that handles both same-service and external service events.

For single external service calls, you can use the `GetEventsAsync` method:

```csharp
var locationEvents = await ExternalDataEvent.GetEventsAsync(httpClient,
    $"{Environment.GetEnvironmentVariable("LocationServiceUrl")}/api/EventRequest",
    projectionsToInit,
    p => p.locationId,
    pointInTime);
```

For Events in a seperate service you must pass an HttpClient and the url of the `EventRequest` endpoint for the service. The Init function with make an http call to the endpoint to get the events. You'll probably need to authenticate and get a bearer token from your authentication service to pass along with the request in a production environment.

#### EventRequest Endpoint Configuration

The `EventRequest` endpoint in each nostify service automatically supports point-in-time queries via a DateTime path parameter:

```csharp
[Function(nameof(EventRequest))]
public async Task<List<Event>> Run(
    [HttpTrigger("post", Route = "EventRequest/{pointInTime:datetime?}")] HttpRequestData req,
    [FromBody] List<Guid> aggregateRootIds,
    DateTime? pointInTime,
    FunctionContext context,
    ILogger log)
```

**Endpoint URL Format:**
- Current events: `POST /api/EventRequest`
- Point-in-time events: `POST /api/EventRequest/2024-01-15T10:30:00.0000000Z`

**DateTime Parameter Constraints:**
- Must be URL-encoded for special characters
- Recommended format: ISO 8601 (`2024-01-15T10:30:00.0000000Z`)
- Supports nullable DateTime (`{pointInTime:datetime?}`)
- Simple dates like `8/25/2025` require URL encoding as `8%2F25%2F2025`

**Body Parameters:**
- Content-Type: `application/json`
- Body: Array of aggregate root IDs (`List<Guid>`)

This endpoint is automatically generated in each nostify service and is used by `ExternalDataEventFactory`, `GetEventsAsync` and `GetMultiServiceEventsAsync` methods to retrieve events for external projections.

### Create New Projection

A `Projection` will have a "base" aggregate when it is defined. Projection create event handlers should subscribe to the create event of the base aggregate.

Adding a new instance of a projection requires implementing `Apply` handlers for all necessary events, and the `GetExternalDataEventsAsync()` method to get events external to the base aggregate when initializing new instances of the projection. **It is strongly recommended to use `ExternalDataEventFactory` in your `GetExternalDataEventsAsync()` implementation** - see [ExternalDataEventFactory (Recommended)](#externaldataeventfactory-recommended) for examples.

This method is called in the event handler function to update the projection with any exsiting external data and then applied and saved to the projection container along with the `Event` signifying the creation of the `Test`

```C#
 //Get projection container
  Container projectionContainer = await _nostify.GetProjectionContainerAsync<TestWithStatus>();
  //Update projection container
  var newProj = await projectionContainer.ApplyAndPersistAsync<TestWithStatus>(newEvent);
  //Initialize projection with external data
  await newProj.InitAsync(_nostify, _httpClient);
```

  The naming convention of the event handler is: `On<Base Aggregate Name>Created_For_<Projection Name>`.  For example: "OnTestCreated_For_TestWithStatus".  The create event of the base aggregate is the only event to subscribe to in this case for most implementations.

### Update Projection

Updating a `Projection` works the same as updating the current state projection of an aggregate, except you're more likely to be subscribing to multiple events and you may be subscribing to various events from multiple services.

For instance, with our `TestWithStatus` projection, we will need to subscribe to the update event for both `Test` and `Status` aggregates to capture and handle them in `Apply` handlers, see example above.

This means we will need two event handler functions, `OnTestUpdated_For_TestWithStatus` and `OnStatusUpdated_For_TestWithStatus`.  Note the naming convention.

They will both take in their respective events and update the projection container. Using `ApplyAndPersistAsync()` for updates to the base aggregate will automatically query the projection using the `id` value, route the event through its configured `[ApplyEvents]` or typed `Apply(...)` handlers, and then save the updated projection back to the data store.

### Delete Projection

For most projections is it appriopriate to delete the item out of the container when the base aggregate is deleted (the `isDeleted` property is set to `true`). 

The naming convention of the event handler is: `On<Base Aggregate Name>Deleted_For_<Projection Name>`.  For example: "OnTestDeleted_For_TestWithStatus". The delete event of the base aggregate is the only event to subscribe to in this case for most implementations.

### Event Handlers

Events are things that have already happened and need to be handled by the system. A Command, as discussed elsewhere in the documentation, becomes an Event after validation.  As an example: the user clicks a button, the system issues an http POST to the command endpoint, it passes authentication and authorization, then the data in the body of the http call is validated, then the command code runs to write an Event to the Event Store with the pertinant payload data.

As such there should not be any validation to perform in an Event Handler, the "thing" has already happened.  An Event Handler is there to process the Event and perform any necessary state updates such as updating the data stored in a Projection container. After the Event is stored, it is published to the event bus (Kafka being used that way in this case), and then the Event Handlers pick it up by subscribing to the event.  Kafka makes sure each Event Handler receives each event it is subscribed to.

The event should be applied to the object's (Aggregate/Projection) current state through `NostifyObject.Apply(IEvent)`, which then routes to attribute-based `[ApplyEvents]` handlers, typed `Apply(SpecificEventType, IEvent)` overloads, or the `Apply(EventType, IEvent)` catch-all. A "Create" event might start with a new instance of the object and then update properties of that object based on the event payload.  

#### Helper Methods

There are a number of methods in the framework to help create Event Handlers. They remove writing a large amount of boilerplate code in most circumstances. There may be Events where the helpers don't really apply, or may be scenarios where you require more performance, but 99% of the time you should leverage these methods to simplify your code.  The templates will create Event Handlers with these methods

##### Create/Update From Single Event

A single "Create" or "Update" Event for an Aggregate or the base Aggregate of a Projection can be handled with a couple lines of code with these helper methods. For an Event Handler for an Aggregate subscribed to a Kafka topic you simply pull the Event out of the triggerEvent, make sure it's not null, then get the container you're going to update out of Cosmos and call the `ApplyAndPersistAsync<T>([event])` method. These will get automatically created by the template.

```C#
public async Task Run([KafkaTrigger(<Trigger Details Here>)] NostifyKafkaTriggerEvent triggerEvent,
    ILogger log)
{
    Event? newEvent = triggerEvent.GetEvent();
    try
    {
        if (newEvent != null)
        {
            //Update aggregate current state projection
            Container currentStateContainer = await _nostify.GetCurrentStateContainerAsync<Test>();
            await currentStateContainer.ApplyAndPersistAsync<Test>(newEvent);
        }                           
    }
    catch (Exception e)
    {
        await _nostify.HandleUndeliverableAsync(nameof(FunctionName), e.Message, newEvent);
    }

    
}
```

The `ApplyAndPersistAsync()` method will deduce the partition key of the object the Event is being applied to by pulling it from the Event and then either create a new instance of the object if needed or do a point read on the database using the `id` Guid property. This keeps RU consumption down and performance high. Once the object has been created or found, the Event is fed into the object's `Apply([event])` method, which is specified by the developer for each object type. The results are then saved back into the database, either creating a new document or overwriting the existing one. In the example above errors are handled by writing them off into a seperate undeliverable container. The above example is for an Aggregate, which only need to handle internal data updates, ie - Events that update Aggregates will have all of the data needed to perform the state changes internal to the Event. This may not hold true for Projections, they may require getting additional data external to the Event. 

##### Multi Apply From A Single Event

Frequently with Projections you will need to apply a single Event to multiple Projections to update data. Use the `MultiApplyAndPersistAsync<P>()` method to facilitate this. You will need to get a reference to the bulk enabled Container and query for the Projections to update. This will frequently follow the pattern shown below:

```C#
public async Task Run([KafkaTrigger(<Trigger details go here>)] NostifyKafkaTriggerEvent triggerEvent,
        ILogger log)
{
    Event? newEvent = triggerEvent.GetEvent();
    try
    {
        if (newEvent != null)
        {
            //Update projection container
            Container projectionContainer = await _nostify.GetBulkProjectionContainerAsync<TestWithStatus>();
            // Get all items with this status id
            List<Guid> testsToUpdate = await projectionContainer.GetItemLinqQueryable<TestWithStatus>()
                .Where(i => i.testStatusId == newEvent.aggregateRootId)
                .Select(i => i.id)
                .ReadAllAsync();
            // Multi apply the event
            await _nostify.MultiApplyAndPersistAsync<TestWithStatus>(projectionContainer, newEvent, testsToUpdate);
        }                       

    }
    catch (Exception e)
    {
        await _nostify.HandleUndeliverableAsync(nameof(OnTestStatusUpdated_For_TestWithStatus), e.Message, newEvent);
    }

    
}
```

### Topics

In `nostify`, each command is published to a message broker topic (Kafka or Azure Event Hubs) for consumption by event handlers. By default, each command creates and subscribes to a separate topic. For example, the `Create_Test` command publishes to a `Create_Test` topic, and the `Update_Test` command publishes to an `Update_Test` topic.

#### Default Behavior: One Topic Per Command

```csharp
// Event handler subscribing to a specific topic
[KafkaTrigger("BrokerList",
    "Create_Test",  // This topic name matches the command name
    ConsumerGroup = "Test")]
public async Task Run(NostifyKafkaTriggerEvent triggerEvent, ILogger log)
{
    await DefaultEventHandlers.HandleAggregateEventAsync<Test>(_nostify, triggerEvent);
}
```

#### Combining Commands with eventTypeFilter

For cost efficiency and when message broker limits are a concern, you can combine multiple commands into a single topic and use the `eventTypeFilter` parameter to filter specific event types. This is particularly important when using **Azure Event Hubs**, as Microsoft limits the number of Event Hubs (topics) per pricing tier:

- **Basic tier**: 10 Event Hubs per namespace
- **Standard tier**: 10 Event Hubs per namespace  
- **Premium/Dedicated tiers**: Higher limits but still constrained

**Example: Combining Create and Update into a Single Topic**

```csharp
// Subscribe to a combined topic that receives both Create and Update events
[KafkaTrigger("BrokerList",
    "Test_Commands",  // Single topic for multiple command types
    ConsumerGroup = "Test")]
public async Task Run(NostifyKafkaTriggerEvent triggerEvent, ILogger log)
{
    // Filter for Create events only
    await DefaultEventHandlers.HandleAggregateEventAsync<Test>(_nostify, triggerEvent, eventTypeFilter: "Create_Test");
}

[KafkaTrigger("BrokerList",
    "Test_Commands",  // Same topic, different filter
    ConsumerGroup = "Test")]
public async Task RunUpdate(NostifyKafkaTriggerEvent triggerEvent, ILogger log)
{
    // Filter for Update events only
    await DefaultEventHandlers.HandleAggregateEventAsync<Test>(_nostify, triggerEvent, eventTypeFilter: "Update_Test");
}
```

When using `eventTypeFilter`, the event handler will only process events matching the specified command name. Events that don't match are ignored, allowing you to:

- **Reduce topic count**: Combine related commands (Create, Update, Delete) into grouped topics
- **Stay within pricing tier limits**: Critical for Event Hubs Standard tier with only 10 Event Hubs
- **Organize by domain**: Group commands by aggregate or bounded context (e.g., `Order_Commands`, `Inventory_Commands`)
- **Maintain separation of concerns**: Each handler still processes only its specific event type

#### When to Use Topic Consolidation

Consider consolidating topics when:

- Using Azure Event Hubs with tier limitations (especially Basic/Standard)
- Managing a large number of aggregates and commands
- Cost optimization is a priority
- Commands are logically related (same aggregate, similar lifecycle)

#### When to Keep Separate Topics

Use separate topics when:

- Using Kafka with no strict topic limits
- Maximum throughput is required (independent scaling per command)
- Complete isolation between command types is needed
- Different retention policies are required per command type

#### Single Event Handlers

The `DefaultEventHandlers` class provides three primary methods for handling individual events:

**HandleAggregateEventAsync** - Applies events to aggregate current state projections:

```C#
[Function(nameof(OnTestCreated))]
public async Task Run([KafkaTrigger("BrokerList", "Create_Test", ...)] NostifyKafkaTriggerEvent triggerEvent, ILogger log)
{
    // Basic usage - applies event to aggregate identified by event.aggregateRootId
    await DefaultEventHandlers.HandleAggregateEventAsync<Test>(_nostify, triggerEvent);
}

// With event type filtering
await DefaultEventHandlers.HandleAggregateEventAsync<Test>(_nostify, triggerEvent, eventTypeFilter: "Create_Test");

// With custom ID targeting - applies event to a different aggregate than event.aggregateRootId
await DefaultEventHandlers.HandleAggregateEventAsync<Test>(
    _nostify, 
    triggerEvent, 
    idToApplyToPropertyName: "targetAggregateId",  // Property name in event payload containing target ID
    eventTypeFilter: "Update_Test"
);

// With RetryOptions for retry support (logger auto-wired from nostify.Logger)
await DefaultEventHandlers.HandleAggregateEventAsync<Test>(
    _nostify,
    triggerEvent,
    retryOptions: new RetryOptions(maxRetries: 3, delay: TimeSpan.FromSeconds(1), retryWhenNotFound: true)
);
```

**HandleProjectionEventAsync** - Applies events to projections with external data initialization:

```C#
[Function(nameof(OnTestCreated_For_TestProjection))]
public async Task Run([KafkaTrigger("BrokerList", "Create_Test", ...)] NostifyKafkaTriggerEvent triggerEvent, ILogger log)
{
    // With HttpClient for external data fetching
    await DefaultEventHandlers.HandleProjectionEventAsync<TestProjection>(
        _nostify, 
        triggerEvent, 
        _httpClient
    );
}

// Without external data (better performance when not needed)
await DefaultEventHandlers.HandleProjectionEventAsync<TestProjection>(
    _nostify, 
    triggerEvent, 
    httpClient: null,
    eventTypeFilter: "Create_Test"
);

// With custom ID targeting
await DefaultEventHandlers.HandleProjectionEventAsync<TestProjection>(
    _nostify, 
    triggerEvent, 
    _httpClient,
    idToApplyToPropertyName: "targetProjectionId",
    eventTypeFilter: "Update_Test"
);
```

**HandleMultiApplyEventAsync** - Applies a single event to multiple projection instances in batches:

```C#
[Function(nameof(OnAggregateUpdated_For_RelatedProjections))]
public async Task Run([KafkaTrigger("BrokerList", "Update_Aggregate", ...)] NostifyKafkaTriggerEvent triggerEvent, ILogger log)
{
    // Applies event to all projections where foreignAggregateId matches event.aggregateRootId
    await DefaultEventHandlers.HandleMultiApplyEventAsync<RelatedProjection>(
        _nostify,
        triggerEvent,
        foreignIdSelector: projection => projection.foreignAggregateId,
        eventTypeFilter: "Update_Aggregate",
        batchSize: 100  // Optional batch size for processing
    );
}

// With RetryOptions for per-item retry (logger auto-wired from nostify.Logger)
await DefaultEventHandlers.HandleMultiApplyEventAsync<RelatedProjection>(
    _nostify,
    triggerEvent,
    foreignIdSelector: projection => projection.foreignAggregateId,
    retryOptions: new RetryOptions(maxRetries: 3, delay: TimeSpan.FromSeconds(1), retryWhenNotFound: true)
);
```

**When to Use Each Handler:**

- **HandleAggregateEventAsync**: Standard aggregate current state updates (Create, Update, Delete)
- **HandleProjectionEventAsync**: Single projection updates that may need external data from other services
- **HandleMultiApplyEventAsync**: When a single aggregate event affects multiple related projections (e.g., updating all orders when a customer is updated)

**idToApplyToPropertyName Feature:**

The `idToApplyToPropertyName` parameter allows events to affect entities other than the event's `aggregateRootId`. Use cases:
- Cross-aggregate effects (e.g., a payment event affecting both Order and Invoice aggregates)
- Projection updates from different aggregate events
- Complex domain logic where events have cascading effects

### Bulk Operations

`nostify` provides comprehensive support for bulk operations on both aggregates and projections, enabling high-performance processing of large datasets.

#### Default Bulk Event Handlers

The `DefaultEventHandlers` class provides built-in methods for handling bulk operations from Kafka trigger events:

**Bulk Create Handlers:**
```C#
// Aggregate bulk create - no filtering
[Function(nameof(OnTestBulkCreated))]
public async Task Run([KafkaTrigger("BrokerList", "BulkCreate_Test", ...)] string[] events, ILogger log)
{
    await DefaultEventHandlers.HandleAggregateBulkCreateEventAsync<Test>(_nostify, events);
}

// Projection bulk create - single event type filter
[Function(nameof(OnTestBulkCreated_For_TestProjection))]
public async Task Run([KafkaTrigger("BrokerList", "Test_Commands", ...)] string[] events, ILogger log)
{
    await DefaultEventHandlers.HandleProjectionBulkCreateEventAsync<TestProjection>(
        _nostify, 
        events, 
        eventTypeFilter: "BulkCreate_Test"
    );
}

// Multiple event type filters
await DefaultEventHandlers.HandleAggregateBulkCreateEventAsync<Test>(
    _nostify, 
    events, 
    new List<string> { "BulkCreate_Test", "BulkImport_Test" }
);

// With RetryOptions for per-item 429 retry during bulk create
await DefaultEventHandlers.HandleAggregateBulkCreateEventAsync<Test>(
    _nostify,
    events,
    new List<string> { "BulkCreate_Test" },
    retryOptions: new RetryOptions(maxRetries: 3, delay: TimeSpan.FromSeconds(1), retryWhenNotFound: false)
);
```

**Bulk Update Handlers:**
```C#
// Aggregate bulk update - uses ApplyAndPersistAsync for each event
[Function(nameof(OnTestBulkUpdated))]
public async Task Run([KafkaTrigger("BrokerList", "BulkUpdate_Test", ...)] string[] events, ILogger log)
{
    await DefaultEventHandlers.HandleAggregateBulkUpdateEventAsync<Test>(_nostify, events);
}

// Projection bulk update with event type filter
[Function(nameof(OnTestBulkUpdated_For_TestProjection))]
public async Task Run([KafkaTrigger("BrokerList", "Test_Commands", ...)] string[] events, ILogger log)
{
    await DefaultEventHandlers.HandleProjectionBulkUpdateEventAsync<TestProjection>(
        _nostify, 
        events, 
        eventTypeFilter: "BulkUpdate_Test"
    );
}
```

**Bulk Delete Handlers:**
```C#
// Aggregate bulk delete
[Function(nameof(OnTestBulkDeleted))]
public async Task Run([KafkaTrigger("BrokerList", "BulkDelete_Test", ...)] string[] events, ILogger log)
{
    await DefaultEventHandlers.HandleAggregateBulkDeleteEventAsync<Test>(_nostify, events);
}

// Projection bulk delete with multiple filters
await DefaultEventHandlers.HandleProjectionBulkDeleteEventAsync<TestProjection>(
    _nostify, 
    events, 
    new List<string> { "BulkDelete_Test", "BulkArchive_Test" }
);
```

#### Default Bulk Command Handlers

The `DefaultCommandHandler` class provides result-first methods for HTTP-triggered bulk operations. Prefer `GetBulk*ResultsAsync` whenever individual outcomes matter. Use `CountBulk*ResultsAsync` only when the number of returned results is sufficient; this count includes failed results. The older `HandleBulk*Async` count methods are obsolete and will be removed in v6.

**Bulk Create:**
```C#
[Function(nameof(BulkCreateTest))]
public async Task<int> Run(
    [HttpTrigger("post", Route = "Test/BulkCreate")] HttpRequestData req,
    ILogger log)
{
    return await DefaultCommandHandler.CountBulkCreateResultsAsync<Test>(
        _nostify,
        new BulkCreate_Test(),
        req,
        userId: currentUserId,
        partitionKey: tenantId,
        batchSize: 100,
        allowRetry: true,
        publishErrorEvents: false
    );
}
```

**Bulk Update:**
```C#
[Function(nameof(BulkUpdateTest))]
public async Task<int> Run(
    [HttpTrigger("patch", Route = "Test/BulkUpdate")] HttpRequestData req,
    ILogger log)
{
    // Request body must contain array of objects with 'id' property
    return await DefaultCommandHandler.CountBulkUpdateResultsAsync<Test>(
        _nostify,
        new BulkUpdate_Test(),
        req,
        userId: currentUserId,
        partitionKey: tenantId,
        batchSize: 100,
        allowRetry: true,
        publishErrorEvents: false
    );
}
```

**Bulk Delete:**
```C#
[Function(nameof(BulkDeleteTest))]
public async Task<int> Run(
    [HttpTrigger("delete", Route = "Test/BulkDelete")] HttpRequestData req,
    ILogger log)
{
    // Request body must contain array of ID strings
    return await DefaultCommandHandler.CountBulkDeleteResultsAsync<Test>(
        _nostify,
        new BulkDelete_Test(),
        req,
        userId: currentUserId,
        partitionKey: tenantId,
        batchSize: 100,
        allowRetry: true,
        publishErrorEvents: false
    );
}

// Alternative: Delete by list of GUIDs (no HTTP request)
List<Guid> idsToDelete = GetIdsToDelete();
int count = await DefaultCommandHandler.CountBulkDeleteResultsAsync<Test>(
    _nostify,
    new BulkDelete_Test(),
    idsToDelete,
    userId: currentUserId,
    partitionKey: tenantId,
    batchSize: 100
);
```

#### Bulk Operation Features

All bulk operation handlers support:

- **Event Type Filtering**: Process only specific event types from combined topics
- **Batch Processing**: Configure batch sizes for optimal performance (default: 100)
- **Retry Logic**: Optional retry on transient failures (`allowRetry` parameter)
- **Error Events**: Optional publishing of error events to Kafka (`publishErrorEvents` parameter)
- **Undeliverable Tracking**: Failed events written to undeliverable events container

**Three Overloads for Flexibility:**
1. **No Filter**: Process all events in the batch
2. **Single Filter**: Process events matching one event type
3. **Multiple Filters**: Process events matching any event type in the list

**Best Practices:**
- Use bulk-enabled containers (call `GetBulkCurrentStateContainerAsync` or `GetBulkProjectionContainerAsync`)
- Configure appropriate batch sizes based on RU availability
- Enable retry logic for production scenarios
- Monitor undeliverable events for processing failures
- Use event type filters when consolidating topics

## Advanced Features

### Error Handling and Undeliverable Events

`nostify` provides robust error handling mechanisms for event processing failures. When an event handler fails to process an event, the framework can capture the failure details and store them for analysis and potential reprocessing.

#### UndeliverableEvent Class

The `UndeliverableEvent` class captures events that fail to process:

```C#
public class UndeliverableEvent
{
    public Guid id { get; set; }
    public string functionName { get; set; }
    public string errorMessage { get; set; }
    public Event undeliverableEvent { get; set; }
    public Guid aggregateRootId { get; set; }
}
```

#### Handling Undeliverable Events

Use the `HandleUndeliverableAsync` method in your event handlers to capture processing failures:

```C#
try
{
    // Event processing logic
    Container currentStateContainer = await _nostify.GetCurrentStateContainerAsync<Test>();
    await currentStateContainer.ApplyAndPersistAsync<Test>(newEvent);
}
catch (Exception e)
{
    await _nostify.HandleUndeliverableAsync(nameof(OnTestCreated), e.Message, newEvent);
}
```

To store the failed event and also publish a typed error event, use the explicit error-event API:

```C#
await _nostify.HandleUndeliverableWithErrorEventAsync(
    nameof(OnTestCreated),
    exception.Message,
    newEvent,
    new HandleProjectionErrorEventType());
```

Built-in error topics are represented by public, parameterless `ErrorEventType` definitions such as `BulkPersistErrorEventType`, `HandleProjectionErrorEventType`, and `HandleMultiApplyEventErrorEventType`. Their logical names are unchanged, so existing Kafka and Event Hubs topic routing remains stable. Newly authored error events use schema version 2.

`ErrorCommand` and the `NostifyErrorEvent(ErrorCommand, ...)` constructor remain obsolete source-compatibility shims. Built-in command names map to their canonical concrete error types. A custom `ErrorCommand` name authors a schema-version-2 event with a non-legacy error type; if that custom name has no discoverable concrete definition when later deserialized, its name and flags are preserved through the general legacy EventType adapter. This preserves wire metadata but does not promise the same custom CLR type after hydration.

#### Custom Exception Handling

The framework includes a `NostifyException` class for library-specific exceptions:

```C#
public class NostifyException : Exception
{
    public NostifyException(string message) : base(message) { }
}
```

### Retry Logic with RetryableContainer

The `RetryableContainer` wraps a Cosmos DB `Container` with configurable retry logic, providing a unified approach to handling transient failures across all Cosmos operations. This replaces ad-hoc retry loops with a consistent, testable pattern.

#### When to Use Retry Logic

Retry logic is valuable in the following scenarios:

- **Eventual consistency handling**: When you read a projection or aggregate immediately after writing, the item may not yet be available due to Cosmos DB replication lag. **You must set `RetryWhenNotFound = true`** (or use `.WithRetry(true)`) to enable retries on 404 NotFound responses in these situations — by default, not-found responses are _not_ retried.
- **Throttling (429 TooManyRequests)**: When your operations exceed provisioned RUs, Cosmos DB returns 429 responses with a `RetryAfter` header. `RetryableContainer` always retries these automatically using the server-provided delay, regardless of your `RetryOptions` settings.
- **Transient network failures**: Temporary connectivity issues between your Azure Functions host and Cosmos DB — socket timeouts, DNS hiccups, load balancer resets — that typically succeed on the next attempt.
- **Bulk event processing spikes**: When a Kafka topic delivers a burst of events and multiple handlers hit the same container simultaneously. Exponential backoff naturally spreads the load and avoids thundering-herd problems.
- **Conflict resolution (409 Conflict)**: When two handlers try to upsert the same projection concurrently, one gets a 409. Retrying with a short delay lets the loser re-read and re-apply cleanly.
- **Saga step resilience**: Saga steps that write to Cosmos as part of a distributed transaction. Retrying transient failures avoids triggering the full compensation chain unnecessarily.
- **Partition splits**: When Cosmos DB splits a physical partition under load, requests targeting that partition can briefly fail. These are fully transient and resolve within seconds.
- **Cold-start / connection warm-up**: The first request after an Azure Functions cold start sometimes fails while the SDK establishes its TCP connection pool. A single retry handles this transparently.

#### Basic Usage

The `.WithRetry()` extension method on `Container` creates an `IRetryableContainer`:

```csharp
// Default: 3 retries, 1s delay, no retry on not-found
var retryable = container.WithRetry(new RetryOptions());
var item = await retryable.ReadItemAsync<MyAggregate>(
    id.ToString(), new PartitionKey(id.ToString()));
```

#### Shorthand for Eventual Consistency

The most common use case is retrying on not-found for eventual consistency. Use the boolean overload:

```csharp
// Shorthand: default options with RetryWhenNotFound = true
var retryable = container.WithRetry(true);
var item = await retryable.ReadItemAsync<MyProjection>(
    id.ToString(), new PartitionKey(id.ToString()));
```

This is equivalent to:

```csharp
var retryable = container.WithRetry(new RetryOptions { RetryWhenNotFound = true });
```

> **Important**: If you are reading data that may not yet exist due to eventual consistency (e.g., a projection that was just created from an event), you **must** set `RetryWhenNotFound` to `true`. The default is `false` because most 404s indicate a genuinely missing item, and retrying those wastes RUs and adds unnecessary latency.

#### Full Configuration

```csharp
var retryable = container.WithRetry(new RetryOptions(
    maxRetries: 5,
    delay: TimeSpan.FromMilliseconds(500),
    retryWhenNotFound: true,
    delayMultiplier: 2.0,
    logRetries: true,
    logger: myLogger
));

var item = await retryable.ApplyAndPersistAsync<MyProjection>(
    evt,
    onExhausted: () => Task.CompletedTask,
    onNotFound: () => Task.CompletedTask,
    onException: (ex) => Task.FromException(ex)
);
```

#### Callback Parameters

All retry methods accept three optional callbacks:

| Callback | Signature | When Invoked |
|----------|-----------|---------------|
| `onExhausted` | `Func<Task>?` | All retry attempts exhausted — item still not found or operation still failing |
| `onNotFound` | `Func<Task>?` | 404 received and `RetryWhenNotFound` is `false` (immediate, no retry) |
| `onException` | `Func<Exception, Task>?` | Non-transient exception occurred. If null, exception propagates normally |

Bulk methods use item-aware exception callbacks:

| Bulk Method | `onException` Signature |
|------------|--------------------------|
| `DoBulkCreateAsync<T>(...)` | `Func<T, Exception, Task>?` |
| `DoBulkUpsertAsync<T>(...)` | `Func<T, Exception, Task>?` |
| `DoBulkCreateEventAsync(...)` | `Func<IEvent, Exception, Task>?` |

If a callback is null, the default behavior applies: exhausted/notFound return `null`, and exceptions propagate.

#### Available Methods

| Method | Description |
|--------|-------------|
| `ApplyAndPersistAsync<T>(event, ...)` | Apply an event to an aggregate/projection and persist |
| `ReadItemAsync<T>(id, partitionKey, ...)` | Read a single item by ID |
| `CreateItemAsync<T>(item, ...)` | Create a new item |
| `UpsertItemAsync<T>(item, ...)` | Create or replace an item |
| `DoBulkCreateAsync<T>(items, ...)` | Bulk create items with per-item 429 retry; container must have bulk enabled |
| `DoBulkUpsertAsync<T>(items, ...)` | Bulk upsert items with per-item 429 retry; container must have bulk enabled |
| `DoBulkCreateEventAsync(events, ...)` | Bulk create events with per-item 429 retry and event partition-key routing; container must have bulk enabled |

#### RetryOptions Properties Reference

| Property | Type | Default | Effect |
|----------|------|---------|--------|
| `MaxRetries` | `int` | `3` | Maximum number of retry attempts before invoking `onExhausted` or returning null. Set to `0` to disable retries entirely (only the initial attempt runs). Higher values improve resilience but increase latency on persistent failures. |
| `Delay` | `TimeSpan` | `1 second` | Base delay between retry attempts. This is the _starting_ delay — if `DelayMultiplier` is set, subsequent delays grow exponentially from this base. Keep this low (100-500ms) for latency-sensitive paths, or higher (1-5s) for background processing. |
| `RetryWhenNotFound` | `bool` | `false` | **Critical for eventual consistency.** When `true`, the retry loop treats a 404 NotFound response as a transient failure and retries. When `false` (default), a 404 immediately invokes `onNotFound` and returns null. **You must set this to `true` when reading items that may not yet be replicated** (e.g., reading a projection immediately after its event was processed). The default is `false` because most 404s indicate a genuinely missing item. |
| `DelayMultiplier` | `double?` | `2.0` | Multiplier for exponential backoff. When `null`, delay is constant across all retries. When set, each retry delay is calculated as `Delay × DelayMultiplier^attempt`. With the default `Delay=1s` and `DelayMultiplier=2.0`, delays are 1s, 2s, 4s, 8s. Use `1.5` for gentler growth. Exponential backoff is recommended for bulk processing and high-contention scenarios to avoid thundering-herd effects. |
| `LogRetries` | `bool` | `false` | When `true`, each retry attempt is logged with the attempt number and reason. Uses the `Logger` property if provided, otherwise falls back to `Console.Error` with a `[nostify:retry]` prefix. Enable this in development/staging to diagnose retry storms, and in production for critical paths where visibility into transient failures is important. |
| `Logger` | `ILogger?` | `null` | An `ILogger` instance for structured logging of retry attempts (logs at `Warning` level). When `null` and `LogRetries` is `true`, falls back to `Console.Error`. Inject your Azure Functions `ILogger` or `ILogger<T>` here for integration with Application Insights, Azure Monitor, or other logging providers. |

#### 429 TooManyRequests Behavior

429 responses are **always** retried, regardless of `MaxRetries`. The retry delay uses the server-provided `RetryAfter` header value, not your configured `Delay`. This ensures your application respects Cosmos DB's throttling guidance and recovers as quickly as possible when RUs become available.

#### Example: Event Handler with Retry

```csharp
// In an Azure Function event handler
[Function("OnOrderCreated")]
public async Task Run(
    [KafkaTrigger(/* ... */)] string eventData)
{
    var nostifyEvent = JsonConvert.DeserializeObject<NostifyKafkaTriggerEvent>(eventData);
    var evt = nostifyEvent.nostifyEvent;

    Container container = await _nostify.GetCurrentStateContainerAsync<Order>();

    // Use .WithRetry(true) for eventual consistency support
    var retryable = container.WithRetry(true);
    await retryable.ApplyAndPersistAsync<Order>(evt);
}
```

#### Testing with MockRetryableContainer

Use `MockRetryableContainer<T>` in unit tests to simulate retry scenarios without Cosmos DB:

```csharp
// Simulate successful apply
var expected = new Order { id = Guid.NewGuid(), Total = 99.99m };
var mock = new MockRetryableContainer<Order>(expected);
var result = await mock.ApplyAndPersistAsync<Order>(someEvent, container);
Assert.Equal(expected.id, result.id);
Assert.Equal(1, mock.ApplyCallCount);

// Simulate not-found
var mock = new MockRetryableContainer<Order>(simulateNotFound: true);
bool notFoundCalled = false;
await mock.ApplyAndPersistAsync<Order>(someEvent, container,
    onNotFound: async () => { notFoundCalled = true; });
Assert.True(notFoundCalled);

// Simulate eventual consistency (not-found for first 2 calls, then success)
var mock = new MockRetryableContainer<Order>(notFoundUntilAttempt: 3, successResult: expected);
```

### Bulk Operations and Performance

#### Bulk Container Operations

For high-throughput scenarios, `nostify` provides bulk operations that can process multiple items efficiently:

```C#
// Get a bulk-enabled container
Container bulkContainer = await _nostify.GetBulkProjectionContainerAsync<TestProjection>();

// Bulk delete operations
await bulkContainer.BulkDeleteAsync<TestProjection>(projectionIdsToDelete);

// Bulk delete from Kafka trigger events
await bulkContainer.BulkDeleteFromEventsAsync<TestProjection>(kafkaTriggerEvents);
```

#### Container Extension Method Signatures

The following extension methods are available on `Container` for bulk operations:

```C#
// Bulk delete by list of Guids (sets TTL to expire items)
public static Task<int> BulkDeleteAsync<P>(this Container container, List<Guid> projectionIdsToDelete)
    where P : NostifyObject;

// Bulk delete by list of objects
public static Task<int> BulkDeleteAsync<P>(this Container container, List<P> projectionsToDelete)
    where P : NostifyObject;

// Bulk delete from Kafka trigger events array
public static Task<int> BulkDeleteFromEventsAsync<P>(this Container container, string[] events)
    where P : NostifyObject;

// Delete all items in container (use with caution)
public static Task<int> DeleteAllBulkAsync<P>(this Container container)
    where P : NostifyObject;

// Bulk upsert items (no retry; for retry support use IRetryableContainer.DoBulkUpsertAsync)
public static Task DoBulkUpsertAsync<T>(this Container container, List<T> itemList)
    where T : IApplyable;
```

#### Multi-Apply Operations

Apply a single event to multiple projections efficiently:

```C#
// Apply single event to multiple projections by ID
await _nostify.MultiApplyAndPersistAsync<TestProjection>(
    bulkContainer, 
    eventToApply, 
    projectionIds, 
    batchSize: 100
);

// Apply single event to multiple projection objects
await _nostify.MultiApplyAndPersistAsync<TestProjection>(
    bulkContainer, 
    eventToApply, 
    projectionsToUpdate, 
    batchSize: 100
);

// With RetryOptions for per-item retry
await _nostify.MultiApplyAndPersistAsync<TestProjection>(
    bulkContainer,
    eventToApply,
    projectionIds,
    batchSize: 100,
    retryOptions: new RetryOptions(maxRetries: 3, delay: TimeSpan.FromSeconds(1), retryWhenNotFound: true)
);
```

#### Bulk Event Processing

Process multiple events in batches. The returned collection has exactly one result per input in the same order; use `InputIndex` when event IDs may repeat:

```C#
// Using boolean allowRetry (delegates to the configurable overload).
IReadOnlyList<BulkPersistEventResult> results = await _nostify.BulkPersistEventsAsync(
    events,
    batchSize: 100,
    allowRetry: true,
    publishErrorEvents: false
);

foreach (BulkPersistEventResult result in results)
{
    if (result.IsSuccess)
    {
        // Created and AlreadyExists (409) are successful terminal outcomes.
        Console.WriteLine($"{result.InputIndex}: {result.EventId} -> {result.Outcome} ({result.StatusCode})");
        continue;
    }

    Console.WriteLine(
        $"{result.InputIndex}: {result.EventId} -> {result.Outcome}; " +
        $"attempts={result.Retry.AttemptCount}; error={result.ErrorMessage}; " +
        $"failureReported={result.Reporting.Succeeded}");
}

// Using configurable RetryOptions for fine-grained 429 handling.
var retryOptions = new RetryOptions(
    maxRetries: 3,
    delay: TimeSpan.FromMilliseconds(500),
    retryWhenNotFound: false,
    delayMultiplier: 2.0
);
IReadOnlyList<BulkPersistEventResult> configuredResults = await _nostify.BulkPersistEventsAsync(
    events,
    batchSize: 100,
    retryOptions: retryOptions,
    publishErrorEvents: true
);

// Using bool allowRetry (delegates to RetryOptions overload with defaults)
await _nostify.BulkApplyAndPersistAsync<TestProjection>(
    bulkContainer, 
    "id", 
    kafkaEvents, 
    allowRetry: true, 
    publishErrorEvents: false
);

// Using configurable RetryOptions for fine-grained control
var applyRetryOptions = new RetryOptions(
    maxRetries: 3,
    delay: TimeSpan.FromMilliseconds(500),
    retryWhenNotFound: false,
    delayMultiplier: 2.0
);
await _nostify.BulkApplyAndPersistAsync<TestProjection>(
    bulkContainer,
    "id",
    kafkaEvents,
    retryOptions: applyRetryOptions,
    publishErrorEvents: false
);
```

### Advanced Querying and Cosmos Extensions

#### Paged Queries with Filtering and Sorting

The `PagedQueryAsync()` extension methods provide server-side pagination, filtering, and sorting for Cosmos DB containers. This is ideal for implementing data tables with user-driven filtering and sorting in your UI.

**Tenant-Based Filtering:**

```C#
// For types that implement ITenantFilterable
var tableState = new TableStateChange
{
    page = 1,
    pageSize = 25,
    sortColumn = "createdDate",
    sortDirection = "desc",  // null defaults to "asc"
    filters = new List<KeyValuePair<string, string>>
    {
        new KeyValuePair<string, string>("status", "active"),
        new KeyValuePair<string, string>("category", "premium")
    }
};

IPagedResult<YourAggregate> result = await container.PagedQueryAsync<YourAggregate>(
    tableState, 
    tenantId
);

// Access results
List<YourAggregate> items = result.items;
int totalCount = result.totalCount;
```

**Custom Partition Key Filtering:**

```C#
// For any partition key property
var tableState = new TableStateChange
{
    page = 2,
    pageSize = 50,
    sortColumn = "name",
    sortDirection = null  // defaults to ascending
};

IPagedResult<YourType> result = await container.PagedQueryAsync<YourType>(
    tableState,
    "userId",      // partition key property name
    userIdValue    // partition key value (Guid)
);
```

**Chaining with LINQ Queries:**

```C#
// Apply custom LINQ filters before pagination
var tableState = new TableStateChange
{
    page = 1,
    pageSize = 20,
    sortColumn = "createdDate",
    sortDirection = "desc"
};

IPagedResult<YourAggregate> result = await container
    .GetItemLinqQueryable<YourAggregate>()
    .Where(x => x.status == "active" && x.amount > 100)
    .PagedQueryAsync(tableState);

// Or with FilteredQuery for partition-scoped queries
IPagedResult<YourAggregate> result = await container
    .FilteredQuery<YourAggregate>(tenantId, x => x.category == "premium")
    .PagedQueryAsync(tableState);
```

**Features:**
- Server-side pagination with `OFFSET`/`LIMIT` queries
- Multiple filters with AND logic
- Case-insensitive sort direction ("asc" or "desc", defaults to "asc" if null)
- Automatic total count calculation
- SQL injection prevention (validates column names with regex)
- Efficient single-partition queries using partition key

**TableStateChange Properties:**
- `page` (int) - Current page number (1-based)
- `pageSize` (int) - Number of items per page
- `sortColumn` (string?) - Column to sort by (nullable, no sorting if null)
- `sortDirection` (string?) - "asc" or "desc" (nullable, defaults to "asc")
- `filters` (List<KeyValuePair<string, string>>?) - Key-value pairs for equality filtering

**Unit Testing with InMemoryQueryExecutor:**

All `PagedQueryAsync` methods accept an optional `IQueryExecutor` parameter, making them easy to test without the Cosmos DB emulator:

```csharp
[Fact]
public async Task PagedQueryAsync_ReturnsCorrectPage()
{
    // Arrange - Create test data
    var tenantId = Guid.NewGuid();
    var testItems = new List<YourAggregate>
    {
        new YourAggregate { tenantId = tenantId, name = "Item1" },
        new YourAggregate { tenantId = tenantId, name = "Item2" },
        new YourAggregate { tenantId = tenantId, name = "Item3" }
    };

    // Create mock container with test data
    var mockContainer = CosmosTestHelpers.CreateMockContainer<YourAggregate>(testItems);

    var tableState = new TableStateChange
    {
        page = 1,
        pageSize = 2,
        sortColumn = "name",
        sortDirection = "asc"
    };

    // Act - Pass InMemoryQueryExecutor to execute queries in-memory
    var result = await mockContainer.Object.PagedQueryAsync<YourAggregate>(
        tableState,
        tenantId,
        InMemoryQueryExecutor.Default);  // Use in-memory execution for testing

    // Assert
    Assert.Equal(2, result.items.Count);
    Assert.Equal(3, result.totalCount);
}
```

#### Filtered Queries for Partition-Scoped LINQ

The `FilteredQuery()` extension methods simplify creating LINQ queries that are scoped to a specific partition. This is useful for efficient queries within a single tenant or partition key.

**Tenant-Based Filtering:**

```C#
// For types that implement ITenantFilterable
IQueryable<YourAggregate> query = container.FilteredQuery<YourAggregate>(
    tenantId,
    item => item.status == "active"
);

// Use LINQ to further refine
var results = await query
    .Where(x => x.createdDate > DateTime.UtcNow.AddDays(-7))
    .OrderByDescending(x => x.createdDate)
    .ToListAsync();
```

**String Partition Key Filtering:**

```C#
// Query with string partition key
IQueryable<YourType> query = container.FilteredQuery<YourType>(
    "partitionKeyValue",
    item => item.amount > 100
);

var results = await query.ReadAllAsync();
```

**PartitionKey Object Filtering:**

```C#
// Query with PartitionKey object for maximum flexibility
var partitionKey = new PartitionKey("someValue");
IQueryable<YourType> query = container.FilteredQuery<YourType>(
    partitionKey
);

// No filter expression - returns all items in partition
var allInPartition = await query.ReadAllAsync();
```

**Features:**
- Three overloads: Guid tenant ID, string partition key, or PartitionKey object
- Optional filter expression for client-side filtering
- Returns standard `IQueryable<T>` for LINQ operations
- Automatically configures partition key in QueryRequestOptions
- Efficient single-partition queries

#### Safe Patch Operations

The framework provides safe patch operations with result tracking:

```C#
// Safe patch with result information
PatchItemResult result = await container.SafePatchItemAsync<TestAggregate>(
    id, 
    partitionKey, 
    patchOperations
);

if (result.PatchedSuccessfully)
{
    // Handle successful patch
}
else if (result.NotFound)
{
    // Handle item not found
}
```

#### Custom LINQ Query Extensions

Use the `NostifyLinqQuery` class for advanced query operations:

```C#
var linqQuery = new NostifyLinqQuery();
var feedIterator = linqQuery.GetFeedIterator(queryable);

// Process results with feed iterator
while (feedIterator.HasMoreResults)
{
    var response = await feedIterator.ReadNextAsync();
    foreach (var item in response)
    {
        // Process each item
    }
}
```

### Testing Utilities

The framework includes testing utilities to facilitate unit testing:

#### IQueryExecutor for Mocking Cosmos Queries

The `IQueryExecutor` interface allows you to mock Cosmos DB LINQ query execution in unit tests without requiring the Cosmos emulator. This is particularly useful for testing code that uses `ExternalDataEvent.GetEventsAsync` or `ExternalDataEventFactory`.

**Interface Definition:**

```csharp
public interface IQueryExecutor
{
    Task<List<T>> ReadAllAsync<T>(IQueryable<T> query);
    Task<T?> FirstOrDefaultAsync<T>(IQueryable<T> query);
    Task<T> FirstOrNewAsync<T>(IQueryable<T> query) where T : new();
    Task<int> CountAsync<T>(IQueryable<T> query);
}
```

**Production Usage (default behavior):**

```csharp
// CosmosQueryExecutor is used by default - no changes needed to existing code
var events = await ExternalDataEvent.GetEventsAsync(
    eventStore, 
    projectionsToInit, 
    p => p.foreignId);
```

**Unit Testing with InMemoryQueryExecutor:**

```csharp
[Fact]
public async Task GetEventsAsync_ReturnsMatchingEvents()
{
    // Arrange - Create mock container with test events
    var testEvents = new List<Event>
    {
        new Event
        {
            aggregateRootId = projection.foreignId,
            timestamp = DateTime.UtcNow,
            eventType = new Create_Test()
        }
    };

    // Use CosmosTestHelpers to create a mock container
    var mockContainer = CosmosTestHelpers.CreateMockContainerWithEvents(testEvents);
    
    var mockNostify = new Mock<INostify>();
    mockNostify.Setup(n => n.GetEventStoreContainerAsync(It.IsAny<bool>()))
        .ReturnsAsync(mockContainer.Object);

    // Act - Pass InMemoryQueryExecutor to execute queries in-memory
    var result = await ExternalDataEvent.GetEventsAsync(
        mockContainer.Object,
        projectionsToInit,
        InMemoryQueryExecutor.Default,  // Use in-memory execution
        pointInTime: null,
        p => p.foreignId);

    // Assert
    Assert.Single(result);
    Assert.Equal(projection.id, result[0].aggregateRootId);
}
```

**Testing ExternalDataEventFactory:**

```csharp
[Fact]
public async Task Factory_GetEventsAsync_ReturnsMatchingEvents()
{
    // Arrange
    var testEvents = new List<Event> { /* ... test events ... */ };
    var mockContainer = CosmosTestHelpers.CreateMockContainerWithEvents(testEvents);
    
    var mockNostify = new Mock<INostify>();
    mockNostify.Setup(n => n.GetEventStoreContainerAsync(It.IsAny<bool>()))
        .ReturnsAsync(mockContainer.Object);

    // Create factory with InMemoryQueryExecutor for testing
    var factory = new ExternalDataEventFactory<MyProjection>(
        mockNostify.Object,
        projectionsToInit,
        httpClient: null,
        pointInTime: null,
        queryExecutor: InMemoryQueryExecutor.Default);  // Enable in-memory testing

    factory.WithSameServiceIdSelectors(p => p.siteId, p => p.ownerId);
    factory.WithSameServiceListIdSelectors(p => p.tagIds);

    // Act
    var result = await factory.GetEventsAsync();

    // Assert
    Assert.NotEmpty(result);
}
```

**Using Dependent Selectors:**

When a projection has foreign key IDs that are populated by events (not known at initialization time), use dependent selectors:

```csharp
// Scenario: Projection has a parentId that is null initially, 
// but gets populated when an event assigns a parent
var factory = new ExternalDataEventFactory<MyProjection>(
    nostify,
    projectionsToInit,
    httpClient,
    queryExecutor: InMemoryQueryExecutor.Default);

// First, get the base events (these populate parentId via the projection's configured event handlers)
factory.WithSameServiceIdSelectors(p => p.siteId);

// Then, get events for IDs populated by the first round of events
factory.WithSameServiceDependantIdSelectors(p => p.parentId);
factory.WithSameServiceDependantListIdSelectors(p => p.childIds);

var result = await factory.GetEventsAsync();
```

**Using Dependent External Event Requestors:**

For multi-level chaining where external service events populate IDs used to fetch from another external service:

```csharp
var factory = new ExternalDataEventFactory<MyProjection>(
    nostify,
    projectionsToInit,
    httpClient);

// Step 1: Get local events
factory.WithSameServiceIdSelectors(p => p.siteId);

// Step 2: Get external events (these may populate externalRefId via the projection's configured event handlers)
factory.WithEventRequestor("https://service1.com/events", p => p.externalId);

// Step 3: Get dependent external events using IDs populated by Step 1 or Step 2
factory.WithDependantEventRequestor("https://service2.com/events", p => p.externalRefId);

var result = await factory.GetEventsAsync();
// Result contains events from: local store, service1, and service2
```

**Testing Container Queries Directly:**

When you need to test code that queries a Cosmos container directly (e.g., using `GetItemLinqQueryable`), you can use `CosmosTestHelpers` to create a mock container with test data:

```csharp
[Fact]
public async Task QueryContainer_ReturnsFilteredResults()
{
    // Arrange - Create test data
    var testProjections = new List<MyProjection>
    {
        new MyProjection { id = Guid.NewGuid(), name = "Active Item", isActive = true },
        new MyProjection { id = Guid.NewGuid(), name = "Inactive Item", isActive = false },
        new MyProjection { id = Guid.NewGuid(), name = "Another Active", isActive = true }
    };

    // Create mock container that returns test data as queryable
    var mockContainer = CosmosTestHelpers.CreateMockContainerWithItems(testProjections);

    // Act - Build and execute your query
    var queryable = mockContainer.Object
        .GetItemLinqQueryable<MyProjection>()
        .Where(p => p.isActive);
    
    // Use InMemoryQueryExecutor to execute the query
    var results = await InMemoryQueryExecutor.Default.ReadAllAsync(queryable);

    // Assert
    Assert.Equal(2, results.Count);
    Assert.All(results, r => Assert.True(r.isActive));
}
```

**Testing Complex Queries with Multiple Conditions:**

```csharp
[Fact]
public async Task ComplexQuery_FiltersAndOrdersCorrectly()
{
    // Arrange
    var now = DateTime.UtcNow;
    var testEvents = new List<Event>
    {
        new Event { aggregateRootId = targetId, timestamp = now.AddDays(-1), eventType = new Create_Test() },
        new Event { aggregateRootId = targetId, timestamp = now.AddDays(-2), eventType = new Update_Test() },
        new Event { aggregateRootId = otherId, timestamp = now, eventType = new Create_Test() }
    };

    var mockContainer = CosmosTestHelpers.CreateMockContainerWithEvents(testEvents);

    // Act - Query with multiple filters
    var queryable = mockContainer.Object
        .GetItemLinqQueryable<Event>()
        .Where(e => e.aggregateRootId == targetId)
        .Where(e => e.timestamp < now)
        .OrderBy(e => e.timestamp);

    var results = await InMemoryQueryExecutor.Default.ReadAllAsync(queryable);

    // Assert
    Assert.Equal(2, results.Count);
    Assert.True(results[0].timestamp < results[1].timestamp);  // Ordered correctly
    Assert.All(results, e => Assert.Equal(targetId, e.aggregateRootId));
}
```

**Testing FirstOrDefaultAsync:**

```csharp
[Fact]
public async Task FindById_ReturnsMatchingItem()
{
    // Arrange
    var targetId = Guid.NewGuid();
    var testItems = new List<MyProjection>
    {
        new MyProjection { id = Guid.NewGuid(), name = "Other" },
        new MyProjection { id = targetId, name = "Target" },
        new MyProjection { id = Guid.NewGuid(), name = "Another" }
    };

    var mockContainer = CosmosTestHelpers.CreateMockContainerWithItems(testItems);

    // Act
    var queryable = mockContainer.Object
        .GetItemLinqQueryable<MyProjection>()
        .Where(p => p.id == targetId);

    var result = await InMemoryQueryExecutor.Default.FirstOrDefaultAsync(queryable);

    // Assert
    Assert.NotNull(result);
    Assert.Equal("Target", result.name);
}

[Fact]
public async Task FindById_ReturnsNullWhenNotFound()
{
    // Arrange
    var testItems = new List<MyProjection>
    {
        new MyProjection { id = Guid.NewGuid(), name = "Item1" }
    };

    var mockContainer = CosmosTestHelpers.CreateMockContainerWithItems(testItems);

    // Act
    var queryable = mockContainer.Object
        .GetItemLinqQueryable<MyProjection>()
        .Where(p => p.id == Guid.NewGuid());  // Non-existent ID

    var result = await InMemoryQueryExecutor.Default.FirstOrDefaultAsync(queryable);

    // Assert
    Assert.Null(result);
}
```

**Key Benefits:**
- **No Cosmos Emulator Required**: Unit tests run without external dependencies
- **Fast Execution**: In-memory query execution is much faster than emulator
- **Full LINQ Support**: `InMemoryQueryExecutor` evaluates LINQ expressions against in-memory collections
- **Backward Compatible**: Existing code works unchanged (defaults to `CosmosQueryExecutor`)

#### Mock HTTP Request Data

```C#
// Create empty HTTP request for testing
var request = MockHttpRequestData.Create();

// Create HTTP request with specific data
var testData = new { name = "Test", value = 42 };
var request = MockHttpRequestData.Create(testData);
```

#### Mock HTTP Response Data

```C#
public class MockHttpResponseData : HttpResponseData
{
    public HttpStatusCode StatusCode { get; set; }
    public HttpHeadersCollection Headers { get; }
    public Stream Body { get; set; }
    public HttpCookies Cookies { get; }
}
```

### Projection Initialization and External Data

#### ExternalDataEventFactory (RECOMMENDED)

The `ExternalDataEventFactory<P>` provides a fluent builder pattern for gathering external data events during projection initialization. **This is the recommended approach for all new projections.** It simplifies complex scenarios involving multiple data sources and dependent IDs.

By default, the factory filters every same-service, HTTP, Kafka, and gRPC result to the ordinal, case-sensitive `eventType.name` values handled by `P`. It discovers and caches handlers declared through `ApplyEventsAttribute` or typed `Apply(ConcreteEventType, IEvent)` overloads. Empty projection mappings are removed, event order is preserved, and primary results are filtered before dependent selectors are evaluated. This prevents unrelated events returned by a shared service or topic from reaching projection dispatch.

If `P` overrides the catch-all `Apply(EventType, IEvent)` method, or otherwise uses dispatch for which a complete finite handler set cannot be inferred, the factory retains all events for compatibility and emits a warning through `INostify.Logger`. Set `removeNonAppliedEvents: false` in the constructor only when the projection intentionally accepts arbitrary event types. Filtering is client-side and does not reduce upstream transport or query cost.

**Basic Usage - Same Service Events:**

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // Add selectors for foreign keys pointing to other aggregates in the same service
    factory.WithSameServiceIdSelectors(
        p => p.customerId,       // Get Customer events
        p => p.shippingAddressId // Get Address events
    );

    // Add list selectors for one-to-many relationships
    factory.WithSameServiceListIdSelectors(
        p => p.lineItemIds,      // Get all LineItem events
        p => p.discountIds       // Get all Discount events
    );

    // External service events - requires httpClient
    if (httpClient != null)
    {
        factory.WithEventRequestor(
            "https://inventory-service/api/EventRequest",
            p => p.warehouseId
        );
        
        factory.WithEventRequestor(
            "https://payment-service/api/EventRequest",
            p => p.paymentMethodId,
            p => p.billingAccountId  // Multiple IDs from same service
        );
    }

    return await factory.GetEventsAsync();
}
```

**Dependent Selectors - IDs Populated by Events:**

Use dependent selectors when foreign key IDs are not known at initialization time but are populated by the first round of events. The factory applies initial events to projection copies, then uses the updated values to fetch additional events.

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // Step 1: Get base aggregate events (these populate assignedWarehouseId via the projection's configured event handlers)
    factory.WithSameServiceIdSelectors(p => p.orderId);

    // Step 2: Get events for IDs that were null initially but populated by Step 1 events
    // These selectors run AFTER Step 1 events are applied to projection copies
    factory.WithSameServiceDependantIdSelectors(
        p => p.assignedWarehouseId,  // Populated by "AssignWarehouse" event
        p => p.assignedCarrierId     // Populated by "AssignCarrier" event
    );

    factory.WithSameServiceDependantListIdSelectors(
        p => p.splitShipmentIds      // Populated when order is split into shipments
    );

    return await factory.GetEventsAsync();
}
```

**Dependent External Requestors - Multi-Level Chaining:**

For complex scenarios where external service events populate IDs used to fetch from another external service:

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // Step 1: Local events
    factory.WithSameServiceIdSelectors(p => p.customerId);

    // Step 2: External service events (may populate fulfillmentCenterId via the projection's configured event handlers)
    factory.WithEventRequestor(
        "https://fulfillment-service/api/EventRequest",
        p => p.fulfillmentRequestId
    );

    // Step 3: Dependent external events - uses IDs populated by Step 1 or Step 2
    // These requestors run AFTER all initial events are applied
    factory.WithDependantEventRequestor(
        "https://warehouse-service/api/EventRequest",
        p => p.fulfillmentCenterId  // This ID comes from fulfillment-service events
    );

    return await factory.GetEventsAsync();
    // Result contains events from: local store, fulfillment-service, and warehouse-service
}
```

**Async Kafka Event Requestors (v4.5.0+):**

For services that expose a Kafka-based event request topic instead of (or in addition to) HTTP, use `WithAsyncEventRequestor` and `WithDependantAsyncEventRequestor`. These work identically to their HTTP counterparts but communicate over Kafka instead:

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // Step 1: Local events
    factory.WithSameServiceIdSelectors(p => p.customerId);

    // Step 2: Async Kafka requestors (no HTTP client required)
    // Sends request to "InventoryService_EventRequest" Kafka topic
    factory.WithAsyncEventRequestor(
        "InventoryService",
        p => p.warehouseId
    );

    // Step 3: Dependent async requestors - uses IDs populated by Steps 1-2
    factory.WithDependantAsyncEventRequestor(
        "ShippingService",
        p => p.shippingProviderId  // Populated by inventory events
    );

    return await factory.GetEventsAsync();
}
```

> **Note:** Async requestors require the target service to have an `AsyncEventRequestHandler` Kafka trigger that 
> listens on the `{ServiceName}_EventRequest` topic. The nostify template (`dotnet new nostify`) generates this 
> handler automatically. Timeout is configurable via the `AsyncEventRequestTimeoutSeconds` environment variable 
> (default: 30 seconds).

**gRPC Event Requestors (v4.5.0+):**

For services that expose a gRPC endpoint, use `WithGrpcEventRequestor` and `WithDependantGrpcEventRequestor`. gRPC uses Protocol Buffers for binary serialization and HTTP/2 for transport, providing lower latency and smaller payloads than HTTP/JSON — ideal for high-throughput service-to-service communication:

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // Step 1: Local events
    factory.WithSameServiceIdSelectors(p => p.customerId);

    // Step 2: gRPC requestors (no HTTP client required)
    // Connects to the target service's gRPC endpoint
    factory.WithGrpcEventRequestor(
        "https://inventory-service:5001",
        p => p.warehouseId
    );

    // Multiple foreign IDs from the same gRPC service
    factory.WithGrpcEventRequestor(
        "https://payment-service:5002",
        p => p.paymentMethodId,
        p => p.billingAccountId
    );

    // Step 3: Dependent gRPC requestors - uses IDs populated by Steps 1-2
    factory.WithDependantGrpcEventRequestor(
        "https://shipping-service:5003",
        p => p.shippingProviderId  // Populated by inventory events
    );

    return await factory.GetEventsAsync();
}
```

**gRPC with Constructor grpcAddress and AuthToken (Centralized Gateway — Recommended):**

When using a centralized gRPC gateway (created via `dotnet new nostifyGrpc`), set `grpcAddress` and `authToken` once in the constructor. Each `WithGrpcEventRequestor` call then only needs the `serviceName`:

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime,
        authToken: "my-secret-api-key",        // set once — applied to all calls below
        grpcAddress: "https://grpc-gateway:5090"); // set once — applied to all calls below

    factory.WithSameServiceIdSelectors(p => p.customerId);

    // Route through a centralized gRPC gateway — no address or token needed per call
    factory.WithGrpcEventRequestor(
        "InventoryService",   // serviceName only; address + token come from constructor
        p => p.warehouseId
    );

    factory.WithGrpcEventRequestor(
        "PaymentService",
        p => p.paymentMethodId,
        p => p.billingAccountId
    );

    // Dependent requestors also use constructor address + token
    factory.WithDependantGrpcEventRequestor(
        "ShippingService",
        p => p.shippingProviderId
    );

    return await factory.GetEventsAsync();
}
```

**gRPC with ServiceName and AuthToken per call (explicit address):**

If you prefer per-call explicit addresses, or need to mix different gRPC servers in the same factory, pass `address` and `serviceName` on each call:

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    factory.WithSameServiceIdSelectors(p => p.customerId);

    // Route through a centralized gRPC gateway with API key auth
    factory.WithGrpcEventRequestor(
        "https://grpc-gateway:5090",          // Gateway address
        serviceName: "InventoryService",       // Routes to InventoryService's event store
        authToken: "my-secret-api-key",        // Sent as 'authorization' gRPC metadata
        p => p.warehouseId
    );

    // Multiple selectors with serviceName + authToken
    factory.WithGrpcEventRequestor(
        "https://grpc-gateway:5090",
        serviceName: "PaymentService",
        authToken: "my-secret-api-key",
        p => p.paymentMethodId,
        p => p.billingAccountId
    );

    // Dependent requestors also support serviceName + authToken
    factory.WithDependantGrpcEventRequestor(
        "https://grpc-gateway:5090",
        serviceName: "ShippingService",
        authToken: "my-secret-api-key",
        p => p.shippingProviderId
    );

    return await factory.GetEventsAsync();
}
```

> **Note:** `serviceName` maps to the proto `service_name` field. The gateway uses it to look up the correct
> `INostify` instance from its service dictionary. When connecting directly to a single-service endpoint
> (not a gateway), `serviceName` can be omitted.

**Bulk-adding pre-built gRPC requestors:**

```C#
// Pre-build requestor objects and add them all at once
var grpcRequestors = new GrpcEventRequester<OrderProjection>[]
{
    new GrpcEventRequester<OrderProjection>("https://inventory-service:5001", p => p.warehouseId),
    new GrpcEventRequester<OrderProjection>("https://payment-service:5002", p => p.paymentMethodId)
};

var factory = new ExternalDataEventFactory<OrderProjection>(
    nostify, projectionsToInit, httpClient, pointInTime);
factory.AddGrpcEventRequestors(grpcRequestors);
var events = await factory.GetEventsAsync();
```

**gRPC with list selectors (one-to-many relationships):**

```C#
// When a projection has a list of foreign IDs
factory.WithGrpcEventRequestor(
    "https://tag-service:5004",
    new Func<OrderProjection, List<Guid?>>[] { p => p.tagIds }
);

// Mixed single and list selectors
factory.WithGrpcEventRequestor(
    "https://fulfillment-service:5005",
    singleSelectors: new Func<OrderProjection, Guid?>[] { p => p.primaryWarehouseId },
    listSelectors: new Func<OrderProjection, List<Guid?>>[] { p => p.backupWarehouseIds }
);
```

> **Note:** gRPC server endpoints require ASP.NET Core with HTTP/2 and cannot run inside Azure Functions.
> Use `dotnet new nostifyGrpc` to create a standalone gRPC event-request gateway — see [gRPC Event Request Server](#grpc-event-request-server).
> The gateway delegates to `DefaultEventRequestHandlers.HandleGrpcEventRequestAsync` for event store queries.

**Complete Example with All Features (HTTP + Kafka + gRPC):**

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<OrderProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient? httpClient = null, 
    DateTime? pointInTime = null)
{
    var factory = new ExternalDataEventFactory<OrderProjection>(
        nostify,
        projectionsToInit,
        httpClient,
        pointInTime);

    // === Primary Selectors (run first) ===
    
    // Same-service single ID selectors
    factory.WithSameServiceIdSelectors(
        p => p.customerId,
        p => p.shippingAddressId
    );

    // Same-service list ID selectors
    factory.WithSameServiceListIdSelectors(
        p => p.lineItemIds
    );

    // External HTTP service requestors
    if (httpClient != null)
    {
        factory.WithEventRequestor(
            "https://inventory-service/api/EventRequest",
            p => p.warehouseId
        );
    }

    // External Kafka async requestors (no HTTP client needed)
    factory.WithAsyncEventRequestor(
        "PaymentService",
        p => p.paymentId
    );

    // External gRPC requestors (no HTTP client needed)
    factory.WithGrpcEventRequestor(
        "https://pricing-service:5001",
        p => p.pricingRuleId
    );

    // === Dependent Selectors (run after initial events are applied) ===
    
    // Same-service dependent IDs (populated by primary events)
    factory.WithSameServiceDependantIdSelectors(
        p => p.assignedCarrierId
    );

    // External dependent HTTP requestors (populated by primary events)
    if (httpClient != null)
    {
        factory.WithDependantEventRequestor(
            "https://carrier-service/api/EventRequest",
            p => p.carrierAccountId  // Populated by carrier assignment event
        );
    }

    // External dependent Kafka async requestors (populated by primary events)
    factory.WithDependantAsyncEventRequestor(
        "FulfillmentService",
        p => p.fulfillmentCenterId  // Populated by payment/carrier events
    );

    // External dependent gRPC requestors (populated by primary events)
    factory.WithDependantGrpcEventRequestor(
        "https://logistics-service:5002",
        p => p.logisticsPartnerId  // Populated by fulfillment events
    );

    return await factory.GetEventsAsync();
}
```

#### Advanced External Data Handling (Legacy Approach)

For projections requiring data from multiple external sources, you can also use the direct `ExternalDataEvent` methods. **However, `ExternalDataEventFactory` is now the recommended approach** for better maintainability and readability.

```C#
public async static Task<List<ExternalDataEvent>> GetExternalDataEventsAsync(
    List<TestProjection> projectionsToInit, 
    INostify nostify, 
    HttpClient httpClient = null, 
    DateTime? pointInTime = null)
{
    var externalEvents = new List<ExternalDataEvent>();
    
    // Get events from same service (different container)
    Container eventStore = await nostify.GetEventStoreContainerAsync();
    var sameServiceEvents = await ExternalDataEvent.GetEventsAsync<TestProjection>(
        eventStore, 
        projectionsToInit, 
        p => p.relatedIds,           // Single foreign ID
        p => p.nestedObjectIds       // List of foreign IDs
    );
    externalEvents.AddRange(sameServiceEvents);
    
    // Get events from external services via HTTP
    if (httpClient != null)
    {
        var externalServiceEvents = await ExternalDataEvent.GetEventsAsync(
            httpClient,
            "https://external-service/api/EventRequest",
            projectionsToInit,
            p => p.externalServiceId
        );
        externalEvents.AddRange(externalServiceEvents);
    }
    
    return externalEvents;
}
```

#### Projection Container Initialization

Initialize entire projection containers:

```C#
// Initialize all projections in a container (rebuilds from event store)
await nostify.InitContainerAsync<TestProjection, TestAggregate>(
    httpClient,
    partitionKeyPath: "/tenantId",
    loopSize: 100
);

// Initialize only uninitialized projections (where initialized == false)
await nostify.InitAllUninitializedAsync<TestProjection>(maxloopSize: 10);

// Or use ProjectionInitializer directly for more control
await nostify.ProjectionInitializer.InitAsync<TestProjection>(
    projectionsToInit,
    nostify,
    httpClient,
    pointInTime: null  // or DateTime for historical state
);
```

The APIs above retain their existing destructive/full-rebuild behavior. For a no-downtime backfill, the generated Durable projection initializer also exposes a rolling endpoint. Rolling initialization is Durable-only: it does not delete the projection container, does not remove orphaned documents, and rewrites each discovered projection while the service remains online.

```http
POST /api/TestProjection_Init/rolling
Content-Type: application/json

{
  "options": {
    "selectedProperties": ["newProperty", "anotherProperty"],
    "maxEtagRetries": 3,
    "initialBackoff": "00:00:01",
    "backoffCoefficient": 2.0,
    "partitionKeyPath": "/tenantId"
  }
}
```

Post `{}` (or `{"options": null}`) to use all default rolling options. When supplying an `options` object, include the retry settings and partition-key path as shown above; invalid or incomplete options such as `{"options": {}}` are rejected by constructor validation rather than silently replaced with defaults. `initialBackoff` is a TimeSpan string.

Omit `selectedProperties` (or pass an empty list) for a full rolling rebuild. In selective mode, Nostify still reconstructs a complete shadow projection before discovering external-data dependencies, then replays cloned events whose payloads contain a selected property. Each replay payload is reduced to `id` plus the selected properties. Existing documents retain unselected fields and their current `initialized` value; a missing document is fully reconstructed and created instead of being written as a sparse document.

Rolling writes use Cosmos ETags and bounded exponential conflict retries. Because the Cosmos SDK does not support `IfMatchEtag` for patch operations, selective conditional writes merge selected values into the point-read document and issue an ETag-guarded replace. If conflicts remain after the configured retries, full mode performs an unconditional upsert and selective mode performs an unconditional patch containing only selected paths. This intentionally favors completion and eventual consistency for hot documents. Cosmos 429 retries are handled independently and do not consume ETag conflict attempts.

### Rehydration and Point-in-Time Queries

#### Aggregate Rehydration

Reconstruct aggregate state from event stream:

```C#
// Rehydrate to current state
TestAggregate aggregate = await _nostify.RehydrateAsync<TestAggregate>(aggregateId);

// Rehydrate to specific point in time
DateTime pointInTime = DateTime.UtcNow.AddDays(-7);
TestAggregate historicalAggregate = await _nostify.RehydrateAsync<TestAggregate>(
    aggregateId, 
    pointInTime
);
```

#### Projection Rehydration

Rehydrate projections with external data:

```C#
TestProjection projection = await _nostify.RehydrateAsync<TestProjection, TestAggregate>(
    projectionId, 
    httpClient
);
```

### Saga Pattern Implementation

`nostify` provides comprehensive support for the Saga pattern to handle long-running, distributed transactions.

#### Saga Class Structure

```C#
public class Saga : ISaga
{
    public Guid id { get; set; }
    public string name { get; set; }
    public SagaStatus status { get; set; }
    public DateTime createdOn { get; set; }
    public DateTime? executionStart { get; set; }
    public DateTime? executionCompletedOn { get; set; }
    public DateTime? rollbackStartedOn { get; set; }
    public DateTime? rollbackCompletedOn { get; set; }
    public string? errorMessage { get; set; }
    public string? rollbackErrorMessage { get; set; }
    public List<SagaStep> steps { get; set; } = new List<SagaStep>();
    
    // Navigation methods
    public ISagaStep? GetCurrentlyExecutingStep();
    public ISagaStep? GetNextStep();
    public ISagaStep? GetLastCompletedStep();
    
    // Step management
    public void AddStep(IEvent stepEvent, IEvent? rollbackEvent = null);
    
    // Execution methods
    public async Task StartAsync(INostify nostify);
    public async Task HandleSuccessfulStepAsync(INostify nostify, object? successData = null);
    public async Task StartRollbackAsync(INostify nostify);
    public async Task HandleSuccessfulStepRollbackAsync(INostify nostify, object? rollbackData = null);
}
```

#### Saga Status Enumeration

```C#
public enum SagaStatus
{
    Pending,              // Saga has not started yet
    InProgress,           // Saga is currently executing
    CompletedSuccessfully, // All steps completed successfully
    RollingBack,          // Saga is rolling back due to failure
    RolledBack,           // Saga rollback completed
    Failed                // Saga failed
}
```

#### Saga Step Implementation

```C#
public class SagaStep : ISagaStep
{
    public int order { get; set; }
    public IEvent stepEvent { get; set; }
    public IEvent? rollbackEvent { get; set; }
    public SagaStepStatus status { get; set; }
    public object? successData { get; set; }
    public object? rollbackData { get; set; }
    public DateTime? executionStart { get; set; }
    public DateTime? executionComplete { get; set; }
    public DateTime? rollbackStart { get; set; }
    public DateTime? rollbackComplete { get; set; }
    public Guid aggregateRootId => stepEvent.aggregateRootId;
}

public enum SagaStepStatus
{
    WaitingForTrigger,
    Triggered,
    CompletedSuccessfully,
    RollingBack,
    RolledBack
}
```

#### Using Sagas

```C#
// Create a saga with steps
var saga = new Saga("OrderProcessingSaga");

// Add steps with events and optional rollback events
var reserveInventoryEvent = new EventFactory().Create<InventoryItem>(
    new Reserve_Inventory(), inventoryId, new { quantity = 5 });
var releaseInventoryEvent = new EventFactory().Create<InventoryItem>(
    new Release_Inventory(), inventoryId, new { quantity = 5 });

saga.AddStep(reserveInventoryEvent, releaseInventoryEvent);

var processPaymentEvent = new EventFactory().Create<Payment>(
    new Process_Payment(), paymentId, new { amount = 99.99 });
var refundPaymentEvent = new EventFactory().Create<Payment>(
    new Refund_Payment(), paymentId, new { amount = 99.99 });

saga.AddStep(processPaymentEvent, refundPaymentEvent);

// Start the saga (persists first step event)
await saga.StartAsync(nostify);

// In event handler, mark step as successful and trigger next step
await saga.HandleSuccessfulStepAsync(nostify, successData: new { transactionId = "abc123" });

// If a step fails, start rollback
await saga.StartRollbackAsync(nostify);

// After rollback event is processed, mark rollback complete
await saga.HandleSuccessfulStepRollbackAsync(nostify);
```

### PropertyCheck for Conditional Property Updates

The `PropertyCheck` class enables conditional property mapping in projections where the same aggregate type appears multiple times (e.g., a projection with both `primaryUserId` and `secondaryUserId`).

#### PropertyCheck Class Signature

```C#
public class PropertyCheck
{
    // Constructor
    public PropertyCheck(
        Guid? projectionIdPropertyValue,  // The ID value to match against event's aggregateRootId
        string eventPropertyName,          // Source property name in event payload
        string projectionPropertyName      // Target property name in projection
    );

    public string eventPropertyName { get; set; }
    public string projectionPropertyName { get; set; }
    public Guid? projectionIdPropertyValue { get; set; }
}
```

#### Usage Example

```C#
public class OrderProjection : NostifyObject, IProjection
{
    public Guid primaryContactId { get; set; }
    public string primaryContactName { get; set; }
    public string primaryContactEmail { get; set; }
    
    public Guid secondaryContactId { get; set; }
    public string secondaryContactName { get; set; }
    public string secondaryContactEmail { get; set; }

    [ApplyEvents(typeof(Update_Contact))]
    private void OnContactUpdated(IEvent eventToApply)
    {
        // Only update properties where the ID matches the event's aggregateRootId
        List<PropertyCheck> propertyChecks = new List<PropertyCheck>
        {
            new PropertyCheck(this.primaryContactId, "name", "primaryContactName"),
            new PropertyCheck(this.primaryContactId, "email", "primaryContactEmail"),
            new PropertyCheck(this.secondaryContactId, "name", "secondaryContactName"),
            new PropertyCheck(this.secondaryContactId, "email", "secondaryContactEmail")
        };
        
        this.UpdateProperties<OrderProjection>(
            eventToApply.aggregateRootId, 
            eventToApply.payload, 
            propertyChecks
        );
    }

}
```

If `eventToApply.aggregateRootId` equals `this.primaryContactId`, only `primaryContactName` and `primaryContactEmail` will be updated.

### Container Management

#### Container Access Methods

```C#
// Get event store container (optionally bulk-enabled)
Container eventStore = await _nostify.GetEventStoreContainerAsync(allowBulk: true);

// Get current state container for an aggregate
Container currentState = await _nostify.GetCurrentStateContainerAsync<TestAggregate>("/tenantId");
Container bulkCurrentState = await _nostify.GetBulkCurrentStateContainerAsync<TestAggregate>("/tenantId");

// Get projection container
Container projection = await _nostify.GetProjectionContainerAsync<TestProjection>("/tenantId");
Container bulkProjection = await _nostify.GetBulkProjectionContainerAsync<TestProjection>("/tenantId");

// Get custom container by name
Container customContainer = await _nostify.GetContainerAsync(
    "CustomContainerName",  // container name
    true,                   // bulk enabled
    "/partitionKey"         // partition key path
);

// Get saga and undeliverable containers
Container sagaContainer = await _nostify.GetSagaContainerAsync();
Container undeliverableContainer = await _nostify.GetUndeliverableEventsContainerAsync();

// Get sequence container
Container sequenceContainer = await _nostify.GetSequenceContainerAsync();
```

#### Low-Level Database Access

```C#
// Get database reference (via Repository for advanced scenarios)
DatabaseRef database = await _nostify.Repository.GetDatabaseAsync(allowBulk: false);
DatabaseRef bulkDatabase = await _nostify.Repository.GetDatabaseAsync(true, throughput: 1000);

// Get container with all options via Repository
Container container = await _nostify.Repository.GetContainerAsync(
    "Events",       // containerName
    "/tenantId",    // partitionKeyPath  
    false,          // allowBulk
    400,            // throughput (null for default)
    true            // verbose logging
);
```

### Sequential Number Generation

`nostify` provides built-in support for generating sequential numbers within partitions, ideal for creating business-friendly identifiers like invoice numbers, order numbers, or ticket IDs.

#### Sequence Class

```C#
public class Sequence
{
    public string id { get; set; }           // Deterministic ID: "{partitionKey}_{name}"
    public string name { get; set; }          // Sequence name within partition
    public long currentValue { get; set; }    // Current sequence value
    public string partitionKey { get; set; }  // Partition key for isolation
    
    // Generate deterministic document ID
    public static string GenerateId(string partitionKeyValue, string sequenceName);
}
```

#### Getting Next Sequence Value

```C#
// Get next value for a sequence (creates sequence starting at 0 if not exists)
// Accepts Guid directly - no need to call .ToString()
long orderNumber = await _nostify.GetNextSequenceValueAsync("OrderNumber", tenantId);
// Returns: 1, 2, 3, ... (increments atomically)

// Get next value with custom starting value (only used if sequence doesn't exist)
long invoiceNumber = await _nostify.GetNextSequenceValueAsync("InvoiceNumber", tenantId, 1000);
// First call returns: 1001 (starts at 1000, increments to 1001)
// Subsequent calls return: 1002, 1003, ...

// String overloads also available for non-Guid partition keys
long storeOrderNum = await _nostify.GetNextSequenceValueAsync("Order", "STORE-NYC");
long storeOrderNum2 = await _nostify.GetNextSequenceValueAsync("Order", "STORE-NYC", 10000);
```

#### Bulk Sequence Generation

For scenarios where you need multiple sequential numbers at once (e.g., bulk order creation), use `GetNextSequenceValuesAsync()` which reserves a range of values in a single atomic database operation:

```C#
// Reserve 100 order numbers atomically (creates sequence starting at 0 if not exists)
SequenceRange orderNumbers = await _nostify.GetNextSequenceValuesAsync("OrderNumber", tenantId, 100);
// Returns: SequenceRange { StartValue = 1, EndValue = 100, Count = 100 }

// Reserve values with custom starting value (only used if sequence doesn't exist)
SequenceRange invoiceNumbers = await _nostify.GetNextSequenceValuesAsync("InvoiceNumber", tenantId, 50, 10000);
// Returns: SequenceRange { StartValue = 10001, EndValue = 10050, Count = 50 }

// String overloads for non-Guid partition keys
SequenceRange storeOrders = await _nostify.GetNextSequenceValuesAsync("Order", "STORE-NYC", 25);
SequenceRange storeOrders2 = await _nostify.GetNextSequenceValuesAsync("Order", "STORE-NYC", 25, 5000);
```

#### SequenceRange Struct

The `SequenceRange` struct provides convenient methods for working with reserved sequences:

```C#
var range = new SequenceRange(1, 100);

// Properties
long start = range.StartValue;  // 1
long end = range.EndValue;      // 100
int count = range.Count;        // 100

// Get all values
long[] allValues = range.ToArray();                    // [1, 2, 3, ..., 100]
IEnumerable<long> enumerable = range.ToEnumerable();   // Lazy enumeration

// Check if value is in range
bool contains = range.Contains(50);  // true
bool outside = range.Contains(101);  // false

// String representation
string str = range.ToString();  // "[1..100] (Count: 100)"
```

#### Bulk Sequence Use Cases

```C#
// Bulk order creation with sequential order numbers
public async Task<List<Order>> CreateBulkOrders(Guid tenantId, List<OrderDto> orderDtos)
{
    // Reserve all order numbers in one atomic operation
    var orderNumbers = await _nostify.GetNextSequenceValuesAsync("OrderNumber", tenantId, orderDtos.Count);
    
    // Assign sequential numbers to each order
    var orders = orderDtos
        .Zip(orderNumbers.ToEnumerable(), (dto, seqNum) => new Order
        {
            Id = Guid.NewGuid(),
            OrderNumber = $"ORD-{seqNum:D8}",
            TenantId = tenantId,
            CustomerId = dto.CustomerId,
            Items = dto.Items
        })
        .ToList();
    
    // Persist all orders...
    return orders;
}

// Import historical data with known starting numbers
public async Task ImportInvoices(Guid tenantId, List<InvoiceDto> invoices)
{
    // Start numbering from 50000 if sequence doesn't exist
    var numbers = await _nostify.GetNextSequenceValuesAsync("Invoice", tenantId, invoices.Count, 49999);
    
    var invoiceNumbers = numbers.ToArray();
    for (int i = 0; i < invoices.Count; i++)
    {
        invoices[i].InvoiceNumber = $"INV-{invoiceNumbers[i]}";
    }
}

// Mixed batch processing with different sequence types
public async Task ProcessBatch(Guid tenantId, int orderCount, int ticketCount)
{
    // Reserve both sequence ranges atomically
    var orderNumbers = await _nostify.GetNextSequenceValuesAsync("Order", tenantId, orderCount);
    var ticketNumbers = await _nostify.GetNextSequenceValuesAsync("Ticket", tenantId, ticketCount);
    
    Console.WriteLine($"Reserved orders: {orderNumbers}");   // [1..100] (Count: 100)
    Console.WriteLine($"Reserved tickets: {ticketNumbers}"); // [1..50] (Count: 50)
}
```

#### How It Works

1. **Atomic Operations**: Uses Cosmos DB patch operations (`PatchOperation.Increment`) for thread-safe increments
2. **Auto-Creation**: Automatically creates the sequence document if it doesn't exist
3. **Conflict Handling**: Retries up to 3 times with exponential backoff on 409 Conflict errors
4. **Partition Isolation**: Each partition (e.g., tenant) has independent sequences

#### Use Cases

```C#
// Multi-tenant invoice numbering (using Guid overload)
public async Task<string> GenerateInvoiceNumber(Guid tenantId)
{
    long seq = await _nostify.GetNextSequenceValueAsync("Invoice", tenantId);
    return $"INV-{seq:D8}"; // INV-00000001, INV-00000002, ...
}

// Order numbers per store location (using string overload)
public async Task<string> GenerateOrderNumber(string storeCode)
{
    long seq = await _nostify.GetNextSequenceValueAsync("Order", storeCode, 10000);
    return $"{storeCode}-{seq}"; // NYC-10001, NYC-10002, ...
}

// Multiple independent sequences per tenant (using Guid overload)
public async Task<(long order, long ticket)> GetNumbers(Guid tenantId)
{
    long orderNum = await _nostify.GetNextSequenceValueAsync("Order", tenantId);
    long ticketNum = await _nostify.GetNextSequenceValueAsync("SupportTicket", tenantId);
    return (orderNum, ticketNum);
}
```

#### Configuration

The sequence container name can be customized in `NostifyCosmosClient`:

```C#
var cosmosClient = new NostifyCosmosClient(
    ApiKey: config["CosmosApiKey"],
    DbName: config["CosmosDbName"],
    EndpointUri: config["CosmosEndpointUri"],
    SequenceContainer: "customSequenceContainer"  // Default: "sequenceContainer"
);
```

The sequence container is automatically created when calling `CreateContainersAsync()` with partition key `/partitionKey`.

#### Complete Example: Order Service with Sequential Order Numbers

This example shows how to integrate sequential numbering into an order creation workflow:

```C#
// OrderAggregate.cs
public class OrderAggregate : NostifyObject, IAggregate
{
    public static string aggregateType => "Order";
    public static string currentStateContainerName => "OrderCurrentState";
    
    public bool isDeleted { get; set; }
    public string orderNumber { get; set; } = string.Empty;  // Human-readable: "ORD-00001234"
    public Guid customerId { get; set; }
    public decimal totalAmount { get; set; }
    public string status { get; set; } = "Pending";

    [ApplyEvents(typeof(Create_Order), typeof(Update_Order))]
    private void OnOrderCreatedOrUpdated(IEvent e)
    {
        UpdateProperties<OrderAggregate>(e.payload);
    }

    [ApplyEvents(typeof(Delete_Order))]
    private void OnOrderDeleted(IEvent e)
    {
        isDeleted = true;
    }

}

// OrderEventTypes.cs
public sealed class Create_Order : EventType
{
    public Create_Order() : base("Create_Order", isNew: true) { }
}
public sealed class Update_Order : EventType
{
    public Update_Order() : base("Update_Order") { }
}
public sealed class Delete_Order : EventType
{
    public Delete_Order() : base("Delete_Order", allowNullPayload: true) { }
}

// Legacy NostifyCommand metadata can still be read from old event envelopes,
// but new events and EventFactory calls must use concrete EventType classes.
```

// CreateOrder.cs - HTTP Trigger
public class CreateOrder
{
    private readonly INostify _nostify;
    
    public CreateOrder(INostify nostify)
    {
        _nostify = nostify;
    }
    
    [Function("CreateOrder")]
    public async Task<HttpResponseData> Run(
        [HttpTrigger(AuthorizationLevel.Function, "post")] HttpRequestData req,
        FunctionContext context)
    {
        // Parse request body
        dynamic orderData = await req.Body.ReadFromRequestBodyAsync();
        Guid tenantId = Guid.Parse(orderData.tenantId.ToString());
        
        // Generate sequential order number for this tenant (Guid overload)
        long sequenceValue = await _nostify.GetNextSequenceValueAsync("OrderNumber", tenantId);
        string orderNumber = $"ORD-{sequenceValue:D8}"; // ORD-00000001, ORD-00000002, etc.
        
        // Create the order with the generated number
        Guid orderId = Guid.NewGuid();
        var payload = new {
            id = orderId,
            tenantId = tenantId,
            orderNumber = orderNumber,
            customerId = orderData.customerId,
            totalAmount = orderData.totalAmount,
            status = "Pending"
        };
        
        // Create and persist the event
        IEvent orderEvent = new EventFactory().Create<OrderAggregate>(
            new Create_Order(), orderId, payload, Guid.Empty, tenantId);
        await _nostify.PersistEventAsync(orderEvent);
        
        var response = req.CreateResponse(HttpStatusCode.Created);
        await response.WriteAsJsonAsync(new { id = orderId, orderNumber = orderNumber });
        return response;
    }
}
```

**Key Points:**
- The sequence is scoped to `tenantId`, so each tenant gets their own independent order number sequence
- Order numbers are human-readable (ORD-00000001) while still maintaining a GUID as the primary key
- The sequence is generated before creating the event, ensuring the order number is included in the payload
- Multiple tenants can simultaneously create orders without conflicts due to partition isolation

### Validation System

The framework includes a validation system for ensuring data integrity when creating events.

#### RequiredForAttribute

Use the `RequiredForAttribute` to specify which properties are required for specific event types. Its `Events` property contains the configured event type names. The overload accepting `Type` values resolves names from concrete `EventType` definitions. The obsolete `Commands` property remains as an alias to the same list for backwards compatibility and will be removed in the next major version:

```C#
public class OrderAggregate : NostifyObject, IAggregate
{
    // Required for Create_Order and invalid when supplied by another event type.
    [RequiredFor(typeof(Create_Order))]
    [OnlyFor(typeof(Create_Order))]
    public string customerName { get; set; }
    
    // The params overload accepts multiple EventType definitions.
    [RequiredFor(typeof(Create_Order), typeof(Update_Order))]
    [OnlyFor(typeof(Create_Order), typeof(Update_Order))]
    public decimal totalAmount { get; set; }
    
    // Standard Required attribute - required for ALL event types
    [Required]
    public Guid customerId { get; set; }

    // Optional as a pair: supplying either date requires both dates.
    [TogetherFor("delivery-window", typeof(Update_Order))]
    public DateTimeOffset? deliveryStartsAt { get; set; }

    [TogetherFor("delivery-window", typeof(Update_Order))]
    public DateTimeOffset? deliveryEndsAt { get; set; }
}
```

`OnlyForAttribute` rejects a supplied property for every event type outside its configured `Events` allowlist, but does not require the property for allowed events. Combining it with `RequiredForAttribute` both requires and restricts the property as shown above. `TogetherForAttribute` creates an optional named group for selected event types: if any property in the group is present, every property in the group must be present. Payload membership determines presence, so an explicit `null` or default value is still present. Adding matching `RequiredForAttribute` metadata to one group member activates the group and requires all of its members. These attributes expose the obsolete `Commands` compatibility alias, which delegates to `Events` and will be removed in the next major version.

Roslyn diagnostic `NOSTIFY_EVENTTYPE_CHECK` makes invalid typed declarations such as `[RequiredFor(typeof(string))]`, `[OnlyFor(typeof(string))]`, and `[TogetherFor("group", typeof(string))]` build errors. Every `typeof(...)` argument must derive from `EventType`.

#### EventFactory Validation

Validation is performed automatically when using `EventFactory.Create<T>()`. Partial payloads do not require validation to be disabled:

```C#
// Validation remains enabled for a partial update payload.
IEvent updated = new EventFactory().Create<OrderAggregate>(
    new Update_Order(),
    id,
    new { status = "Shipped" });

// Skip validation only for an intentional import or compatibility scenario.
IEvent imported = new EventFactory().NoValidate().Create<OrderAggregate>(
    new Import_Order(),
    id,
    importedPayload);

// Events with no payload skip validation automatically.
IEvent deleted = new EventFactory().CreateNullPayloadEvent(new Delete_Order(), aggregateId);
```

Do not call `NoValidate()` merely because a Create or Update payload is partial. Normal validation accepts omitted optional properties while still rejecting unknown properties and enforcing `[Required]`, matching `[RequiredFor(...)]`, `[OnlyFor(...)]`, active `[TogetherFor(...)]` groups, and constraints on supplied values.

## Performance Considerations

### Bulk Operations

- Always use bulk-enabled containers for high-throughput scenarios
- Configure appropriate batch sizes (typically 100-1000 items)
- Enable retry logic for transient failures
- Monitor RU consumption and adjust throughput accordingly

### Query Optimization

- Use partition keys effectively to avoid cross-partition queries
- Implement proper indexing strategies
- Use `ReadAllAsync()` for small result sets
- Use feed iterators for large result sets

### Memory Management

- `NostifyCosmosClient` implements `IDisposable`; dispose instances your application owns, while allowing the dependency-injection container to dispose container-owned instances
- Use appropriate batch sizes for bulk operations
- Consider using pagination for large data sets
- Monitor memory usage in long-running processes

### Event Store Optimization

- Use appropriate TTL settings for event data
- Implement event archiving strategies for long-term storage
- Consider event snapshotting for frequently accessed aggregates
- Monitor and optimize event store throughput

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Confluent.Kafka;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace nostify.Tests;

/// <summary>
/// Tests for DefaultCommandHandler covering:
/// - HandleBulkUpdateAsync throws NostifyException when the request body deserializes to null
/// - HandleBulkDeleteAsync (HttpRequestData overloads) throws NostifyException when the request body deserializes to null
/// - PersistEventAsync contract: HandleUndeliverableAsync is called and exception is re-thrown on failure
/// </summary>
public class DefaultCommandHandlersTests
{
    private readonly Mock<INostify> _mockNostify;

    public DefaultCommandHandlersTests()
    {
        _mockNostify = new Mock<INostify>();
        _mockNostify.Setup(n => n.MaxMessageSize).Returns(NostifyFactory.DefaultMaxMessageSize);
        _mockNostify
            .Setup(n => n.HandleUndeliverableAsync(
                It.IsAny<string>(), It.IsAny<string>(), It.IsAny<IEvent>()))
            .Returns(Task.CompletedTask);
        _mockNostify
            .Setup(n => n.BulkPersistEventsAsync(
                It.IsAny<List<IEvent>>(), It.IsAny<int?>(), It.IsAny<RetryOptions?>(), It.IsAny<bool>()))
            .ReturnsAsync((List<IEvent> events, int? _, RetryOptions? _, bool _) => CreateSuccessfulResults(events));
        _mockNostify
            .Setup(n => n.PersistEventAsync(
                It.IsAny<IEvent>()))
            .Returns(Task.CompletedTask);
        _mockNostify
            .Setup(n => n.DefaultRetryOptions)
            .Returns(new RetryOptions());
    }

    #region Helpers

    /// <summary>
    /// Creates an HttpRequestData whose body contains the given raw JSON string.
    /// </summary>
    private static HttpRequestData CreateRequestWithRawBody(string rawJson)
    {
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddFunctionsWorkerDefaults();

        var bodyStream = new MemoryStream(Encoding.UTF8.GetBytes(rawJson));
        var context = new Mock<Microsoft.Azure.Functions.Worker.FunctionContext>();
        context.SetupProperty(c => c.InstanceServices, serviceCollection.BuildServiceProvider());

        var request = new Mock<HttpRequestData>(context.Object);
        request.Setup(r => r.Body).Returns(bodyStream);
        request.Setup(r => r.CreateResponse()).Returns(new MockHttpResponseData(context.Object));

        return request.Object;
    }

    #endregion

    #region HandleBulkUpdateAsync – null body

    [Fact]
    public async Task HandleBulkUpdateAsync_RetryOptionsOverload_NullBody_ThrowsNostifyException()
    {
        // "null" is valid JSON for null, so DeserializeObject returns null
        var req = CreateRequestWithRawBody("null");
        var command = new NostifyCommand("BulkUpdate");

        var ex = await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkUpdateAsync<TestAggregate>(
                _mockNostify.Object, command, req,
                default, default, 100, (RetryOptions?)null));

        Assert.Contains("deserialize", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HandleBulkUpdateAsync_BoolOverload_NullBody_ThrowsNostifyException()
    {
        var req = CreateRequestWithRawBody("null");
        var command = new NostifyCommand("BulkUpdate");

        await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkUpdateAsync<TestAggregate>(
                _mockNostify.Object, command, req,
                batchSize: 100, allowRetry: false));
    }

    [Fact]
    public async Task HandleBulkUpdateAsync_ValidBody_DoesNotThrow()
    {
        var id = Guid.NewGuid();
        var body = JsonConvert.SerializeObject(new[] { new { id = id.ToString(), name = "Test" } });
        var req = CreateRequestWithRawBody(body);
        var command = new NostifyCommand("BulkUpdate");

        // Should not throw; returns count of objects
        var count = await DefaultCommandHandler.HandleBulkUpdateAsync<TestAggregate>(
            _mockNostify.Object, command, req,
            default, default, 100, (RetryOptions?)null);

        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"id\":\"not-a-guid\"}")]
    public async Task HandleBulkUpdateAsync_WithMissingOrInvalidId_ThrowsArgumentException(string itemJson)
    {
        var req = CreateRequestWithRawBody($"[{itemJson}]");
        var command = new NostifyCommand("BulkUpdate");

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            DefaultCommandHandler.HandleBulkUpdateAsync<TestAggregate>(
                _mockNostify.Object,
                command,
                req,
                default,
                default,
                100,
                retryOptions: null));

        Assert.Contains("valid 'id'", exception.Message, StringComparison.Ordinal);
        _mockNostify.Verify(n => n.BulkPersistEventsAsync(
            It.IsAny<List<IEvent>>(),
            It.IsAny<int?>(),
            It.IsAny<RetryOptions?>(),
            It.IsAny<bool>()), Times.Never);
    }

    #endregion

    #region HandleBulkDeleteAsync (HttpRequestData) – null body

    [Fact]
    public async Task HandleBulkDeleteAsync_HttpRequestData_RetryOptionsOverload_NullBody_ThrowsNostifyException()
    {
        var req = CreateRequestWithRawBody("null");
        var command = new NostifyCommand("BulkDelete");

        var ex = await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkDeleteAsync<TestAggregate>(
                _mockNostify.Object, command, req,
                default, default, 100, (RetryOptions?)null));

        Assert.Contains("deserialize", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HandleBulkDeleteAsync_HttpRequestData_BoolOverload_NullBody_ThrowsNostifyException()
    {
        var req = CreateRequestWithRawBody("null");
        var command = new NostifyCommand("BulkDelete");

        await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkDeleteAsync<TestAggregate>(
                _mockNostify.Object, command, req,
                allowRetry: false));
    }

    [Fact]
    public async Task HandleBulkDeleteAsync_HttpRequestData_EmptyBody_ThrowsNostifyException()
    {
        var req = CreateRequestWithRawBody("   ");
        var command = new NostifyCommand("BulkDelete");

        NostifyException exception = await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkDeleteAsync<TestAggregate>(
                _mockNostify.Object,
                command,
                req,
                default,
                default,
                100,
                retryOptions: null));

        Assert.Contains("null or empty", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleBulkDeleteAsync_HttpRequestData_MalformedJson_ThrowsDescriptiveNostifyException()
    {
        var req = CreateRequestWithRawBody("[not-json]");
        var command = new NostifyCommand("BulkDelete");

        NostifyException exception = await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkDeleteAsync<TestAggregate>(
                _mockNostify.Object,
                command,
                req,
                default,
                default,
                100,
                retryOptions: null));

        Assert.Contains("Failed to deserialize request body to list of IDs", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleBulkDeleteAsync_HttpRequestData_InvalidGuid_ThrowsArgumentException()
    {
        var req = CreateRequestWithRawBody("[\"not-a-guid\"]");
        var command = new NostifyCommand("BulkDelete");

        ArgumentException exception = await Assert.ThrowsAsync<ArgumentException>(() =>
            DefaultCommandHandler.HandleBulkDeleteAsync<TestAggregate>(
                _mockNostify.Object,
                command,
                req,
                default,
                default,
                100,
                retryOptions: null));

        Assert.Contains("not-a-guid", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HandleBulkDeleteAsync_HttpRequestData_ValidBody_DoesNotThrow()
    {
        var ids = new[] { Guid.NewGuid().ToString(), Guid.NewGuid().ToString() };
        var body = JsonConvert.SerializeObject(ids);
        var req = CreateRequestWithRawBody(body);
        var command = new NostifyCommand("BulkDelete");

        var count = await DefaultCommandHandler.HandleBulkDeleteAsync<TestAggregate>(
            _mockNostify.Object, command, req,
            default, default, 100, (RetryOptions?)null);

        Assert.Equal(2, count);
    }

    #endregion

    #region Single-event handlers use PersistEventAsync(IEvent)

    [Theory]
    [InlineData("patch")]
    [InlineData("post")]
    [InlineData("delete")]
    [InlineData("bulk-create")]
    [InlineData("bulk-update")]
    [InlineData("bulk-delete")]
    public async Task CommandHandlers_ConfiguredSmallMessageLimit_RejectBeforePersistence(string handler)
    {
        _mockNostify.Setup(n => n.MaxMessageSize).Returns(100);

        await Assert.ThrowsAsync<NostifyException>(() => InvokeSizeTestHandler(handler, "value"));

        _mockNostify.Verify(n => n.PersistEventAsync(It.IsAny<IEvent>()), Times.Never);
        _mockNostify.Verify(n => n.BulkPersistEventsAsync(
            It.IsAny<List<IEvent>>(), It.IsAny<int?>(), It.IsAny<RetryOptions?>(), It.IsAny<bool>()), Times.Never);
    }

    [Theory]
    [InlineData("patch")]
    [InlineData("post")]
    [InlineData("bulk-create")]
    [InlineData("bulk-update")]
    public async Task CommandHandlers_ConfiguredLargeMessageLimit_PersistAboveDefault(string handler)
    {
        _mockNostify.Setup(n => n.MaxMessageSize).Returns(2_000_000);

        await InvokeSizeTestHandler(handler, new string('x', 1_000_000));

        if (handler.StartsWith("bulk-", StringComparison.Ordinal))
        {
            _mockNostify.Verify(n => n.BulkPersistEventsAsync(
                It.IsAny<List<IEvent>>(), It.IsAny<int?>(), It.IsAny<RetryOptions?>(), It.IsAny<bool>()), Times.Once);
        }
        else
        {
            _mockNostify.Verify(n => n.PersistEventAsync(It.IsAny<IEvent>()), Times.Once);
        }
    }

    private Task InvokeSizeTestHandler(string handler, string name)
    {
        var id = Guid.NewGuid();
        var command = new NostifyCommand("SizeTest");
        return handler switch
        {
            "patch" => DefaultCommandHandler.HandlePatchAsync<TestAggregate>(
                _mockNostify.Object, command, new { name }, id),
            "post" => DefaultCommandHandler.HandlePostAsync<TestAggregate>(
                _mockNostify.Object, command, JObject.FromObject(new { name })),
            "delete" => DefaultCommandHandler.HandleDeleteAsync<TestAggregate>(_mockNostify.Object, command, id),
            "bulk-create" => DefaultCommandHandler.GetBulkCreateResultsAsync(
                _mockNostify.Object, command, new List<TestAggregate> { new() { name = name } },
                default, default, 100, retryOptions: null),
            "bulk-update" => DefaultCommandHandler.GetBulkUpdateResultsAsync<TestAggregate>(
                _mockNostify.Object, command,
                CreateRequestWithRawBody(JsonConvert.SerializeObject(new[] { new { id, name } })),
                default, default, 100, retryOptions: null),
            "bulk-delete" => DefaultCommandHandler.GetBulkDeleteResultsAsync<TestAggregate>(
                _mockNostify.Object, command, new List<Guid> { id }, default, default, 100, retryOptions: null),
            _ => throw new ArgumentOutOfRangeException(nameof(handler))
        };
    }

    [Fact]
    public async Task HandlePatchAsync_WithOnlyChangedProperties_PersistsPartialPayloadAndLeavesOmittedPropertiesUnchanged()
    {
        IEvent? persistedEvent = null;
        _mockNostify
            .Setup(n => n.PersistEventAsync(It.IsAny<IEvent>()))
            .Callback<IEvent>(@event => persistedEvent = @event)
            .Returns(Task.CompletedTask);

        var aggregateId = Guid.NewGuid();

        // A typical UI PATCH sends only the changed field; the ID is supplied separately by the route.
        var result = await DefaultCommandHandler.HandlePatchAsync<TestAggregate>(
            _mockNostify.Object,
            new NostifyCommand("PatchTestAggregate"),
            new { name = "Updated" },
            aggregateId);

        Assert.Equal(aggregateId, result);
        Assert.NotNull(persistedEvent);
        Assert.Equal(aggregateId, persistedEvent.aggregateRootId);

        JObject payload = JObject.FromObject(persistedEvent.payload!);
        JProperty changedProperty = Assert.Single(payload.Properties());
        Assert.Equal("name", changedProperty.Name);
        Assert.Equal("Updated", changedProperty.Value.Value<string>());

        // Applying the emitted event proves an omitted property is not reset to its default value.
        var aggregate = new TestAggregate { name = "Original", isDeleted = true };
        aggregate.Apply(persistedEvent);
        Assert.Equal("Updated", aggregate.name);
        Assert.True(aggregate.isDeleted);

        _mockNostify.Verify(n => n.PersistEventAsync(It.IsAny<IEvent>()), Times.Once);
        _mockNostify.Verify(n => n.BulkPersistEventsAsync(It.IsAny<List<IEvent>>(), It.IsAny<int?>(), It.IsAny<RetryOptions?>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task HandlePostAsync_WithOnlyProvidedProperties_PersistsPartialPayloadWithGeneratedMetadata()
    {
        IEvent? persistedEvent = null;
        _mockNostify
            .Setup(n => n.PersistEventAsync(It.IsAny<IEvent>()))
            .Callback<IEvent>(@event => persistedEvent = @event)
            .Returns(Task.CompletedTask);

        // UI creation payloads do not need to materialize the complete aggregate object.
        dynamic postObj = JObject.FromObject(new { name = "Created" });

        var result = await DefaultCommandHandler.HandlePostAsync<TestAggregate>(
            _mockNostify.Object,
            new NostifyCommand("CreateTestAggregate", isNew: true),
            postObj);

        Assert.NotEqual(Guid.Empty, result);
        Assert.NotNull(persistedEvent);
        Assert.Equal(result, persistedEvent.aggregateRootId);

        JObject payload = JObject.FromObject(persistedEvent.payload!);
        Assert.Equal("Created", payload.Value<string>("name"));
        Assert.Equal(result, payload.Value<Guid>("id"));
        Assert.Equal(Guid.Empty, payload.Value<Guid>("tenantId"));
        Assert.False(payload.ContainsKey("isDeleted"));
        Assert.Equal(3, payload.Properties().Count());

        _mockNostify.Verify(n => n.PersistEventAsync(It.IsAny<IEvent>()), Times.Once);
        _mockNostify.Verify(n => n.BulkPersistEventsAsync(It.IsAny<List<IEvent>>(), It.IsAny<int?>(), It.IsAny<RetryOptions?>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task HandleDeleteAsync_UsesSingleEventPersist()
    {
        _mockNostify
            .Setup(n => n.PersistEventAsync(It.IsAny<IEvent>()))
            .Returns(Task.CompletedTask);

        var aggregateId = Guid.NewGuid();

        var result = await DefaultCommandHandler.HandleDeleteAsync<TestAggregate>(
            _mockNostify.Object,
            new NostifyCommand("DeleteTestAggregate"),
            aggregateId);

        Assert.Equal(aggregateId, result);
        _mockNostify.Verify(n => n.PersistEventAsync(It.IsAny<IEvent>()), Times.Once);
        _mockNostify.Verify(n => n.BulkPersistEventsAsync(It.IsAny<List<IEvent>>(), It.IsAny<int?>(), It.IsAny<RetryOptions?>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task HandleBulkCreateAsync_MissingPartitionProperty_ThrowsDescriptiveNostifyException()
    {
        var command = new NostifyCommand("BulkCreate", isNew: true);
        var items = new List<TestAggregate> { new() };

        NostifyException exception = await Assert.ThrowsAsync<NostifyException>(() =>
            DefaultCommandHandler.HandleBulkCreateAsync(
                _mockNostify.Object,
                command,
                items,
                default,
                Guid.NewGuid(),
                100,
                retryOptions: null,
                partitionKeyName: "missingPartition"));

        Assert.Contains("missingPartition", exception.Message, StringComparison.Ordinal);
        Assert.Contains("was not found", exception.Message, StringComparison.Ordinal);
    }

    #endregion

    #region PersistEventAsync – undeliverable contract

    /// <summary>
    /// A test-only subclass of <see cref="Nostify"/> that overrides the two virtual I/O boundary
    /// methods so the real <see cref="Nostify.PersistEventAsync"/> implementation can run under test:
    ///   - <see cref="GetEventStoreContainerAsync"/> returns a caller-supplied fake container or throws
    ///     a caller-supplied exception, depending on which constructor was used.
    ///   - <see cref="HandleUndeliverableAsync"/> records arguments without touching Cosmos.
    /// </summary>
    private sealed class TestableNostify : Nostify
    {
        private readonly Container? _fakeEventContainer;
        private readonly Exception? _containerException;

        public List<(string FunctionName, string ErrorMessage, IEvent Event)> UndeliverableCalls { get; } = new();

        /// <summary>Simulates a successful container resolution that returns the supplied fake.</summary>
        public TestableNostify(Container fakeEventContainer)
            : base(
                new NostifyCosmosClient(),
                "/tenantId",
                Guid.Empty,
                "localhost:9092",
                new Mock<IProducer<string, string>>().Object,
                new Mock<System.Net.Http.IHttpClientFactory>().Object)
        {
            _fakeEventContainer = fakeEventContainer;
        }

        /// <summary>Simulates a container-resolution failure (GetEventStoreContainerAsync throws).</summary>
        public TestableNostify(Exception containerException)
            : base(
                new NostifyCosmosClient(),
                "/tenantId",
                Guid.Empty,
                "localhost:9092",
                new Mock<IProducer<string, string>>().Object,
                new Mock<System.Net.Http.IHttpClientFactory>().Object)
        {
            _containerException = containerException;
        }

        public override Task<Container> GetEventStoreContainerAsync(bool allowBulk = false)
        {
            if (_containerException != null)
                return Task.FromException<Container>(_containerException);
            return Task.FromResult(_fakeEventContainer!);
        }

        public override Task HandleUndeliverableAsync(
            string functionName, string errorMessage, IEvent eventToHandle)
        {
            UndeliverableCalls.Add((functionName, errorMessage, eventToHandle));
            return Task.CompletedTask;
        }
    }

    /// <summary>
    /// Exercises the real <see cref="Nostify.PersistEventAsync"/> implementation: when the
    /// underlying event-store write throws, the production catch block must call
    /// <see cref="Nostify.HandleUndeliverableAsync"/> and then re-throw the original exception.
    ///
    /// Uses <see cref="TestableNostify"/> (a concrete subclass) so the production code runs end-to-end
    /// without touching real Cosmos — only the two virtual I/O boundaries are swapped out.
    /// </summary>
    [Fact]
    public async Task PersistEventAsync_OnException_HandleUndeliverableCalledAndExceptionPropagates()
    {
        // Arrange: a mock Container whose CreateItemAsync always throws
        var failure = new InvalidOperationException("Cosmos DB write failed");
        var mockContainer = new Mock<Container>();
        mockContainer
            .Setup(c => c.CreateItemAsync(
                It.IsAny<IEvent>(), It.IsAny<PartitionKey?>(),
                It.IsAny<ItemRequestOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

        var nostify = new TestableNostify(mockContainer.Object);

        var testEvent = new Event
        {
            id = Guid.NewGuid(),
            aggregateRootId = Guid.NewGuid(),
            command = new NostifyCommand("TestCommand"),
            timestamp = DateTime.UtcNow,
            userId = Guid.NewGuid(),
            partitionKey = Guid.NewGuid(),
            payload = new { name = "Test" }
        };

        // Act: the REAL PersistEventAsync runs; it must re-throw the original exception
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            nostify.PersistEventAsync(testEvent));

        // Assert: the original exception identity is preserved
        Assert.Same(failure, thrown);

        // Assert: HandleUndeliverableAsync was called exactly once with the right context
        Assert.Single(nostify.UndeliverableCalls);
        var call = nostify.UndeliverableCalls[0];
        Assert.Equal(nameof(Nostify.PersistEventAsync), call.FunctionName);
        Assert.Equal(failure.Message, call.ErrorMessage);
        Assert.Same(testEvent, call.Event);
    }

    /// <summary>
    /// Exercises the real <see cref="Nostify.PersistEventAsync"/> implementation: when
    /// <see cref="Nostify.GetEventStoreContainerAsync"/> throws (container resolution failure),
    /// the production catch block must call <see cref="Nostify.HandleUndeliverableAsync"/> and
    /// re-throw the original exception.  This verifies that the try/catch covers the full method
    /// body, including the container-resolution step.
    /// </summary>
    [Fact]
    public async Task PersistEventAsync_ContainerResolutionFails_HandleUndeliverableCalledAndExceptionPropagates()
    {
        // Arrange: TestableNostify whose GetEventStoreContainerAsync throws
        var failure = new InvalidOperationException("Cosmos container not found");
        var nostify = new TestableNostify(failure);

        var testEvent = new Event
        {
            id = Guid.NewGuid(),
            aggregateRootId = Guid.NewGuid(),
            command = new NostifyCommand("TestCommand"),
            timestamp = DateTime.UtcNow,
            userId = Guid.NewGuid(),
            partitionKey = Guid.NewGuid(),
            payload = new { name = "Test" }
        };

        // Act: the REAL PersistEventAsync runs; it must re-throw the original exception
        var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            nostify.PersistEventAsync(testEvent));

        // Assert: the original exception identity is preserved
        Assert.Same(failure, thrown);

        // Assert: HandleUndeliverableAsync was called exactly once with the right context
        Assert.Single(nostify.UndeliverableCalls);
        var call = nostify.UndeliverableCalls[0];
        Assert.Equal(nameof(Nostify.PersistEventAsync), call.FunctionName);
        Assert.Equal(failure.Message, call.ErrorMessage);
        Assert.Same(testEvent, call.Event);
    }

    [Fact]
    public async Task GetBulkDeleteResultsAsync_WhenPersistenceResultFails_ReturnsFailureAndCountIncludesIt()
    {
        Guid aggregateRootId = Guid.NewGuid();
        var failure = new BulkPersistEventResult
        {
            InputIndex = 0,
            EventId = Guid.NewGuid(),
            Outcome = BulkPersistEventOutcome.RetryExhausted,
            StatusCode = HttpStatusCode.TooManyRequests,
            ErrorMessage = "throttled"
        };
        _mockNostify
            .Setup(n => n.BulkPersistEventsAsync(
                It.IsAny<List<IEvent>>(),
                It.IsAny<int?>(),
                It.IsAny<RetryOptions?>(),
                It.IsAny<bool>()))
            .ReturnsAsync([failure]);

        IReadOnlyList<BulkPersistEventResult> results = await DefaultCommandHandler.GetBulkDeleteResultsAsync<TestAggregate>(
            _mockNostify.Object,
            new NostifyCommand("BulkDelete"),
            [aggregateRootId],
            default,
            default,
            100,
            retryOptions: null);
        int count = await DefaultCommandHandler.CountBulkDeleteResultsAsync<TestAggregate>(
            _mockNostify.Object,
            new NostifyCommand("BulkDelete"),
            [aggregateRootId],
            default,
            default,
            100,
            retryOptions: null);

        Assert.Single(results);
        Assert.Same(failure, results[0]);
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData(nameof(DefaultCommandHandler.HandleBulkCreateAsync))]
    [InlineData(nameof(DefaultCommandHandler.HandleBulkUpdateAsync))]
    [InlineData(nameof(DefaultCommandHandler.HandleBulkDeleteAsync))]
    public void LegacyBulkCountMethods_AreObsoleteAndScheduledForV6Removal(string methodName)
    {
        System.Reflection.MethodInfo[] methods = typeof(DefaultCommandHandler).GetMethods()
            .Where(method => method.Name == methodName && method.ReturnType == typeof(Task<int>))
            .ToArray();

        Assert.NotEmpty(methods);
        Assert.All(methods, method =>
        {
            ObsoleteAttribute obsolete = Assert.IsType<ObsoleteAttribute>(
                method.GetCustomAttributes(typeof(ObsoleteAttribute), inherit: false).Single());
            Assert.Contains("v6", obsolete.Message, StringComparison.OrdinalIgnoreCase);
            Assert.False(obsolete.IsError);
        });
    }

    [Fact]
    public async Task PersistEventAsync_DoesNotUseCustomRetryContainer()
    {
        var failure = new CosmosException("Too many requests", HttpStatusCode.TooManyRequests, 0, string.Empty, 0);
        var mockContainer = new Mock<Container>();
        mockContainer
            .Setup(c => c.CreateItemAsync(
                It.IsAny<IEvent>(), It.IsAny<PartitionKey?>(),
                It.IsAny<ItemRequestOptions>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

        var nostify = new TestableNostify(mockContainer.Object);

        var testEvent = new Event
        {
            id = Guid.NewGuid(),
            aggregateRootId = Guid.NewGuid(),
            command = new NostifyCommand("TestCommand"),
            timestamp = DateTime.UtcNow,
            userId = Guid.NewGuid(),
            partitionKey = Guid.NewGuid(),
            payload = new { name = "Test" }
        };

        var thrown = await Assert.ThrowsAsync<CosmosException>(() =>
            nostify.PersistEventAsync(testEvent));

        Assert.Same(failure, thrown);
        mockContainer.Verify(c => c.CreateItemAsync(
            It.IsAny<IEvent>(), It.IsAny<PartitionKey?>(),
            It.IsAny<ItemRequestOptions>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    #endregion

    /// <summary>Creates one successful persistence result per mocked input event.</summary>
    private static IReadOnlyList<BulkPersistEventResult> CreateSuccessfulResults(List<IEvent> events)
    {
        var results = new List<BulkPersistEventResult>(events.Count);
        for (int index = 0; index < events.Count; index++)
        {
            results.Add(new BulkPersistEventResult
            {
                InputIndex = index,
                EventId = events[index].id,
                Outcome = BulkPersistEventOutcome.Created,
                StatusCode = System.Net.HttpStatusCode.Created
            });
        }

        return results;
    }
}

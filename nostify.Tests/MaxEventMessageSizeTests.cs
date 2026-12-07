using System;
using System.Linq;
using System.Text;
using Confluent.Kafka;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Xunit;

namespace nostify.Tests;

public class MaxEventMessageSizeTests
{
    private sealed class SizeEventType : EventType
    {
        public SizeEventType() : base("Size_Test") { }
    }

    private sealed class OversizedMetadataEventType : EventType
    {
        public OversizedMetadataEventType() : base(new string('n', 3_000)) { }
    }

    private sealed class SizeAggregate : NostifyObject, IAggregate
    {
        public static string aggregateType => "SizeAggregate";
        public static string currentStateContainerName => "SizeAggregateCurrentState";
        public bool isDeleted { get; set; }
        public string? text { get; set; }

        protected override void Apply(EventType eventType, IEvent eventToApply)
        {
        }
    }

    private sealed class MutablePayload
    {
        public string? shortText { get; set; }
        public NestedPayload? nested { get; set; }
    }

    private sealed class NestedPayload
    {
        public string? longText { get; set; }
    }

    [Fact]
    public void ValidateEventMessageSize_WhenBelowLimit_ReturnsSameEvent()
    {
        var @event = CreateEvent(new { text = "small" });
        int size = SerializedSize(@event);

        IEvent result = @event.ValidateEventMessageSize(size + 1);

        Assert.Same(@event, result);
    }

    [Fact]
    public void ValidateEventMessageSize_WhenExactlyAtLimit_Throws()
    {
        var @event = CreateEvent(new { text = "boundary" });
        int size = SerializedSize(@event);

        Assert.Throws<NostifyException>(() => @event.ValidateEventMessageSize(size));
    }

    [Fact]
    public void ValidateEventMessageSize_WhenAboveLimit_Throws()
    {
        var @event = CreateEvent(new { text = new string('x', 200) });

        Assert.Throws<NostifyException>(() => @event.ValidateEventMessageSize(100));
    }

    [Fact]
    public void ValidateEventMessageSize_CountsUtf8BytesRatherThanCharacters()
    {
        var multibyteEvent = CreateEvent(new { text = new string('界', 20) });
        string serialized = JsonConvert.SerializeObject(multibyteEvent);
        int characterBasedLimit = serialized.Length + 1;

        Assert.True(Encoding.UTF8.GetByteCount(serialized) >= characterBasedLimit);
        Assert.Throws<NostifyException>(() => multibyteEvent.ValidateEventMessageSize(characterBasedLimit));
    }

    [Fact]
    public void ValidateEventMessageSize_WithTruncation_TruncatesLargestNestedStringAndKeepsOneKiBHeadroom()
    {
        var payload = new MutablePayload
        {
            shortText = new string('s', 1_500),
            nested = new NestedPayload { longText = new string('界', 4_000) }
        };
        var @event = CreateEvent(payload);
        int maxMessageSize = 4_000;

        IEvent result = @event.ValidateEventMessageSize(maxMessageSize, truncateLargePayloadString: true);

        Assert.Same(@event, result);
        Assert.True(SerializedSize(@event) < maxMessageSize - 1_024);
        JObject truncatedPayload = JObject.FromObject(@event.payload!);
        Assert.Equal(new string('s', 1_500), truncatedPayload[nameof(MutablePayload.shortText)]!.Value<string>());
        Assert.True(truncatedPayload[nameof(MutablePayload.nested)]![nameof(NestedPayload.longText)]!.Value<string>()!.Length < 4_000);
    }

    [Fact]
    public void PayloadHasProperty_AfterTruncation_UsesJsonObjectProperties()
    {
        var @event = CreateEvent(new { text = new string('x', 5_000), flag = true, optional = (string?)null });

        Assert.True(@event.PayloadHasProperty("flag"));
        @event.ValidateEventMessageSize(3_000, truncateLargePayloadString: true);

        Assert.IsType<JObject>(@event.payload);
        Assert.True(@event.PayloadHasProperty("text"));
        Assert.True(@event.PayloadHasProperty("flag"));
        Assert.True(@event.PayloadHasProperty("optional"));
        Assert.False(@event.PayloadHasProperty("Flag"));
        Assert.False(@event.PayloadHasProperty("missing"));
        Assert.False(@event.PayloadHasProperty("Count"));
    }

    [Fact]
    public void ValidateEventMessageSize_WithTruncation_TruncatesMultipleLargestStringsUntilTargetIsMet()
    {
        var originalPayload = new MutablePayload
        {
            shortText = new string('a', 2_000),
            nested = new NestedPayload { longText = new string('界', 1_000) }
        };
        var @event = CreateEvent(originalPayload);
        int maxMessageSize = 3_000;

        @event.ValidateEventMessageSize(maxMessageSize, truncateLargePayloadString: true);

        Assert.True(SerializedSize(@event) < maxMessageSize - 1_024);
        JObject truncatedPayload = JObject.FromObject(@event.payload!);
        Assert.True(truncatedPayload[nameof(MutablePayload.shortText)]!.Value<string>()!.Length < 2_000);
        Assert.True(truncatedPayload[nameof(MutablePayload.nested)]![nameof(NestedPayload.longText)]!.Value<string>()!.Length < 1_000);
        Assert.Equal(new string('a', 2_000), originalPayload.shortText);
        Assert.Equal(new string('界', 1_000), originalPayload.nested!.longText);
    }

    [Fact]
    public void ValidateEventMessageSize_WhenCombinedStringTruncationIsInsufficient_ThrowsTransactionally()
    {
        var originalPayload = new MutablePayload
        {
            shortText = new string('a', 100),
            nested = new NestedPayload { longText = new string('界', 100) }
        };
        var @event = new Event(
            new OversizedMetadataEventType(),
            Guid.NewGuid(),
            originalPayload,
            Guid.NewGuid(),
            Guid.NewGuid());

        Assert.Throws<NostifyException>(() =>
            @event.ValidateEventMessageSize(2_000, truncateLargePayloadString: true));
        Assert.Same(originalPayload, @event.payload);
        Assert.Equal(new string('a', 100), originalPayload.shortText);
        Assert.Equal(new string('界', 100), originalPayload.nested!.longText);
    }

    [Fact]
    public void ValidateEventMessageSize_WithTruncation_SupportsImmutableNestedPayloadAndMultibyteText()
    {
        var @event = CreateEvent(new
        {
            nested = new
            {
                text = string.Concat(Enumerable.Repeat("😀", 3_000))
            }
        });

        @event.ValidateEventMessageSize(3_500, truncateLargePayloadString: true);

        Assert.True(SerializedSize(@event) < 3_500 - 1_024);
        string truncatedText = JObject.FromObject(@event.payload!)["nested"]!["text"]!.Value<string>()!;
        Assert.True(truncatedText.Length >= 2);
        Assert.True(char.IsHighSurrogate(truncatedText[^2]));
        Assert.True(char.IsLowSurrogate(truncatedText[^1]));
    }

    [Fact]
    public void ValidateEventMessageSize_WithTruncationAndNoStrings_ThrowsWithoutMutatingPayload()
    {
        var originalPayload = new { nested = new { value = 42 } };
        var @event = CreateEvent(originalPayload);

        Assert.Throws<NostifyException>(() =>
            @event.ValidateEventMessageSize(100, truncateLargePayloadString: true));
        Assert.Same(originalPayload, @event.payload);
    }

    [Fact]
    public void ValidateEventMessageSize_WhenLargestStringCannotProvideHeadroom_ThrowsWithoutMutatingPayload()
    {
        var originalPayload = new MutablePayload
        {
            shortText = "tiny",
            nested = new NestedPayload { longText = "also tiny" }
        };
        var @event = CreateEvent(originalPayload);
        int exactSerializedSize = SerializedSize(@event);

        Assert.Throws<NostifyException>(() =>
            @event.ValidateEventMessageSize(exactSerializedSize, truncateLargePayloadString: true));
        Assert.Same(originalPayload, @event.payload);
        Assert.Equal("also tiny", originalPayload.nested!.longText);
    }

    [Fact]
    public void EventFactory_Defaults_EnableMessageSizeValidationAtKafkaDefault()
    {
        var factory = new EventFactory();

        Assert.True(factory.ValidateMaxMessageSize);
        Assert.Equal(NostifyFactory.DefaultMaxMessageSize, factory.MaxMessageSize);
        Assert.Equal(1_000_000, factory.MaxMessageSize);
    }

    [Fact]
    public void EventFactory_NoValidate_DisablesPayloadAndMessageSizeValidation()
    {
        var factory = new EventFactory();

        EventFactory result = factory.NoValidate();

        Assert.Same(factory, result);
        Assert.False(factory.ValidatePayload);
        Assert.False(factory.ValidateMaxMessageSize);
    }

    [Fact]
    public void EventFactory_TruncatePayload_ReturnsSameFactoryAndTruncatesDuringCreate()
    {
        var factory = new EventFactory
        {
            MaxMessageSize = 3_000,
            ValidatePayload = false
        };

        EventFactory returned = factory.TruncatePayload();
        IEvent @event = factory.Create<SizeAggregate>(
            new SizeEventType(),
            Guid.NewGuid(),
            new { text = new string('x', 5_000) });

        Assert.Same(factory, returned);
        Assert.True(SerializedSize(@event) < factory.MaxMessageSize - 1_024);
    }

    [Fact]
    public void EventFactory_AllCreatePathsApplyMessageSizeValidation()
    {
        var factory = new EventFactory
        {
            MaxMessageSize = 100,
            ValidatePayload = false
        };
        var payloadWithId = new { id = Guid.NewGuid(), text = "value" };

        Assert.Throws<NostifyException>(() => factory.Create<SizeAggregate>(new SizeEventType(), Guid.NewGuid(), payloadWithId));
        Assert.Throws<NostifyException>(() => factory.Create<SizeAggregate>(new SizeEventType(), payloadWithId));
        Assert.Throws<NostifyException>(() => factory.Create<SizeAggregate>(
            new SizeEventType(), Guid.NewGuid().ToString(), payloadWithId, Guid.NewGuid().ToString(), Guid.NewGuid().ToString()));
        Assert.Throws<NostifyException>(() => factory.CreateNullPayloadEvent(new SizeEventType(), Guid.NewGuid()));
        Assert.Throws<NostifyException>(() => factory.CreateNullPayloadEvent(
            new SizeEventType(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString()));
    }

    [Fact]
    public void EventFactory_NoValidate_AllowsOversizedEvent()
    {
        var factory = new EventFactory { MaxMessageSize = 100 }.NoValidate();

        IEvent @event = factory.Create<SizeAggregate>(
            new SizeEventType(), Guid.NewGuid(), new { text = new string('x', 1_000) });

        Assert.True(SerializedSize(@event) > factory.MaxMessageSize);
    }

    [Fact]
    public void AddedInterfaceMembers_HaveCompatibleDefaultImplementations()
    {
        Assert.False(typeof(IEvent).GetMethod(nameof(IEvent.ValidateEventMessageSize))!.IsAbstract);
        Assert.False(typeof(INostify).GetProperty(nameof(INostify.MaxMessageSize))!.GetMethod!.IsAbstract);

        IEvent thirdPartyEvent = new ThirdPartyEvent { payload = new { text = "small" } };

        Assert.Same(thirdPartyEvent, thirdPartyEvent.ValidateEventMessageSize(10_000));
    }

    [Fact]
    public void WithKafka_WhenMaximumIsOmitted_UsesKafkaDefaultWithoutWritingProducerOverride()
    {
        NostifyConfig config = NostifyFactory.WithKafka("localhost:9092");

        Assert.Equal(1_000_000, config.MaxMessageSize);
        Assert.Null(config.producerConfig.MessageMaxBytes);
    }

    [Fact]
    public void WithKafka_WithExplicitMaximum_StoresAndConfiguresSameLimit()
    {
        NostifyConfig config = NostifyFactory.WithKafka("localhost:9092", null, null, 2, 750_000);

        Assert.Equal(750_000, config.MaxMessageSize);
        Assert.Equal(750_000, config.producerConfig.MessageMaxBytes);
    }

    [Fact]
    public void WithKafka_LegacyUrlReconfigurationAfterExplicitMaximum_ClearsOverrideAndUsesDefault()
    {
        NostifyConfig config = NostifyFactory.WithKafka("first:9092", null, null, 2, 750_000);

        NostifyConfig returned = config.WithKafka("second:9092");

        Assert.Same(config, returned);
        Assert.Equal(NostifyFactory.DefaultMaxMessageSize, config.MaxMessageSize);
        Assert.Null(config.producerConfig.MessageMaxBytes);
    }

    [Fact]
    public void WithKafka_ProducerConfig_UsesItsExplicitMaximumOrKafkaDefault()
    {
        var explicitProducer = new ProducerConfig
        {
            BootstrapServers = "localhost:9092",
            MessageMaxBytes = 640_000
        };
        var defaultProducer = new ProducerConfig { BootstrapServers = "localhost:9092" };

        Assert.Equal(640_000, NostifyFactory.WithKafka(explicitProducer).MaxMessageSize);
        Assert.Equal(1_000_000, NostifyFactory.WithKafka(defaultProducer).MaxMessageSize);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void WithKafka_ProducerConfigWithNonpositiveMaximum_Throws(int messageMaxBytes)
    {
        var producerConfig = new ProducerConfig
        {
            BootstrapServers = "localhost:9092",
            MessageMaxBytes = messageMaxBytes
        };

        Assert.Throws<ArgumentOutOfRangeException>(() => NostifyFactory.WithKafka(producerConfig));
    }

    [Fact]
    public void WithKafka_InvalidMaximum_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NostifyFactory.WithKafka("localhost:9092", null, null, 2, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            NostifyFactory.WithKafka(new ProducerConfig { BootstrapServers = "localhost:9092" }, -1));
    }

    [Fact]
    public void Build_PropagatesBrokerNeutralMaximum()
    {
        NostifyConfig config = NostifyFactory
            .WithCosmos("test-key", "test-db", "https://test.documents.azure.com:443/")
            .WithKafka("localhost:9092", null, null, 2, 712_345);

        using var nostify = Assert.IsType<Nostify>(config.Build());

        Assert.Equal(712_345, nostify.MaxMessageSize);
        Assert.Equal(712_345, ((INostify)nostify).MaxMessageSize);
    }

    [Fact]
    public void WithKafka_LegacySignaturesRemainAvailableForBinaryCompatibility()
    {
        Type[] staticUrlParameters = { typeof(string), typeof(string), typeof(string), typeof(int) };
        Type[] extensionUrlParameters = { typeof(NostifyConfig), typeof(string), typeof(string), typeof(string), typeof(int) };

        Assert.NotNull(typeof(NostifyFactory).GetMethod(nameof(NostifyFactory.WithKafka), staticUrlParameters));
        Assert.NotNull(typeof(NostifyFactory).GetMethod(nameof(NostifyFactory.WithKafka), extensionUrlParameters));
        Assert.NotNull(typeof(NostifyFactory).GetMethod(nameof(NostifyFactory.WithKafka), new[] { typeof(ProducerConfig) }));
        Assert.NotNull(typeof(NostifyFactory).GetMethod(nameof(NostifyFactory.WithKafka), new[] { typeof(NostifyConfig), typeof(ProducerConfig) }));
    }

    // Models a source-compatible third-party implementation compiled without the newly added member.
    private sealed class ThirdPartyEvent : IEvent
    {
        public DateTime timestamp { get; set; }
        public Guid partitionKey { get; set; }
        public Guid userId { get; set; }
        public Guid id { get; set; }
        public EventType eventType { get; set; } = new SizeEventType();
        public NostifyCommand command { get; set; } = new NostifyCommand("Size_Test");
        public Guid aggregateRootId { get; set; }
        public object? payload { get; set; }
        public int schemaVersion => 1;

        public bool PayloadHasProperty(string propertyName) => false;

        public T GetPayload<T>() => JsonConvert.DeserializeObject<T>(JsonConvert.SerializeObject(payload))!;

        public IEvent ValidatePayload<T>(bool throwErrorIfExtraProps = true) where T : class => this;
    }

    private static Event CreateEvent(object payload)
    {
        return new Event(new SizeEventType(), Guid.NewGuid(), payload, Guid.NewGuid(), Guid.NewGuid());
    }

    private static int SerializedSize(IEvent @event)
    {
        return Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(@event));
    }
}

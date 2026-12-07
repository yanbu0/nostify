using System;
using System.Text;
using Newtonsoft.Json;

namespace nostify;

/// <summary>
/// Provides source-compatible complete-message size validation for <see cref="IEvent"/> implementations.
/// </summary>
public static class EventMessageSizeExtensions
{
    /// <summary>
    /// Validates that a serialized event is strictly smaller than the specified UTF-8 byte limit.
    /// </summary>
    /// <remarks>
    /// Concrete <see cref="Event"/> instances retain the full transactional truncation behavior. For
    /// third-party event implementations, non-truncating validation remains available without requiring
    /// a new interface implementation; truncation is rejected because Nostify cannot guarantee the
    /// implementation's payload mutation semantics.
    /// </remarks>
    /// <param name="eventToValidate">The event to validate.</param>
    /// <param name="maxMessageSize">The positive strict maximum serialized size, in UTF-8 bytes.</param>
    /// <param name="truncateLargePayloadString">Whether truncation may be attempted.</param>
    /// <returns>The same event instance.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="eventToValidate"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="maxMessageSize"/> is not positive.</exception>
    /// <exception cref="NostifyException">The serialized event does not fit, or safe truncation is unavailable.</exception>
    public static IEvent ValidateEventMessageSize(
        this IEvent eventToValidate,
        int maxMessageSize,
        bool truncateLargePayloadString = false)
    {
        ArgumentNullException.ThrowIfNull(eventToValidate);
        if (maxMessageSize <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(maxMessageSize),
                maxMessageSize,
                "Maximum message size must be positive.");
        }

        if (eventToValidate is Event concreteEvent)
        {
            return concreteEvent.ValidateEventMessageSize(maxMessageSize, truncateLargePayloadString);
        }

        int serializedSize = Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(eventToValidate));
        if (serializedSize < maxMessageSize)
        {
            return eventToValidate;
        }

        string suffix = truncateLargePayloadString
            ? " Safe payload truncation is only available for Nostify Event instances."
            : string.Empty;
        throw new NostifyException(
            $"Serialized event size {serializedSize} bytes must be smaller than the {maxMessageSize}-byte maximum.{suffix}");
    }
}

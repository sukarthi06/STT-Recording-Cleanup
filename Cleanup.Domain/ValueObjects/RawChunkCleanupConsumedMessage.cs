namespace Cleanup.Domain.ValueObjects;

/// <summary>
/// A raw chunk cleanup message paired with the delivery tag needed to
/// acknowledge or reject it later.
/// </summary>
public record RawChunkCleanupConsumedMessage(WavConversionCompletedMessage Payload, ulong DeliveryTag);
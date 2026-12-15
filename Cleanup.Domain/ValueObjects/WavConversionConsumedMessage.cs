namespace Cleanup.Domain.ValueObjects;

/// <summary>
/// A wavconversion.completed message handed off from the queue, paired with the
/// delivery tag needed to acknowledge or reject it later.
/// </summary>
public record WavConversionConsumedMessage(WavConversionCompletedMessage Payload, ulong DeliveryTag);
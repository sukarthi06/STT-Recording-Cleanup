namespace Cleanup.Domain.ValueObjects;

public record RawAudioCleanupConsumedMessage(WavConversionCompletedMessage Payload, ulong DeliveryTag);

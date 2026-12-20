namespace Cleanup.Domain.ValueObjects;
/// <summary>
/// A diarization.ready message for chunk diarization cleanup, paired with the
/// delivery tag needed to acknowledge or reject it later.
/// </summary>
public record ChunkDiarizationCleanupConsumedMessage(DiarizationReadyMessage Payload, ulong DeliveryTag);

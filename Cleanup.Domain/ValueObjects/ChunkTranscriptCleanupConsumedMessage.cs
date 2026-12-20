namespace Cleanup.Domain.ValueObjects;

/// <summary>
/// A diarization.ready message for chunk transcript cleanup, paired with the
/// delivery tag needed to acknowledge or reject it later.
/// </summary>
public record ChunkTranscriptCleanupConsumedMessage(DiarizationReadyMessage Payload, ulong DeliveryTag);
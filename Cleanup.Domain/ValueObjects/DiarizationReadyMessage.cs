namespace Cleanup.Domain.ValueObjects;

/// <summary>
/// Published by SpeakerService to the "diarization.ready" fanout exchange once the
/// consolidated diarization is saved. Property names must match the publisher (PascalCase JSON).
/// </summary>
public record DiarizationReadyMessage(
    Guid RecordingId,
    DateTimeOffset CompletedAt);
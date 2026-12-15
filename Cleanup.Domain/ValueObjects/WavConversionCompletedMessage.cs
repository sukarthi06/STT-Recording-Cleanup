namespace Cleanup.Domain.ValueObjects;

/// <summary>
/// Published by WavConverterService to the "wavconversion.completed" fanout exchange
/// once the full WAV is saved. Property names must match the publisher (PascalCase JSON).
/// </summary>
public record WavConversionCompletedMessage(
    Guid RecordingId,
    DateTimeOffset CompletedAt);
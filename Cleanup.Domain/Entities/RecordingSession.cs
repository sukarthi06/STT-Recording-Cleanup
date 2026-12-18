using Cleanup.Domain.ValueObjects;

namespace Cleanup.Domain.Entities;

/// <summary>The parts of a recording the raw audio cleanup needs.</summary>
public class RecordingSession
{
    public RecordingId RecordingId { get; set; } = default!;
    public string? StoragePath { get; set; }
    public string? WavPath { get; set; }
}
namespace Cleanup.Application.Interfaces;

public interface IRawChunkStorage
{
    /// <summary>
    /// Deletes the raw audio file of <paramref name="chunk"/>. Returns false when there was
    /// nothing to delete, so a redelivered message can safely run again.
    /// </summary>
    Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct);
}
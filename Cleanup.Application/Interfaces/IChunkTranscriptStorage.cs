namespace Cleanup.Application.Interfaces;

public interface IChunkTranscriptStorage
{
    /// <summary>
    /// Deletes the transcript file of <paramref name="chunk"/>. Returns false when there was
    /// nothing to delete, so a redelivered message can safely run again.
    /// </summary>
    Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct);
}
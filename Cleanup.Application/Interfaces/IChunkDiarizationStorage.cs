namespace Cleanup.Application.Interfaces;

public interface IChunkDiarizationStorage
{
    /// <summary>
    /// Deletes the diarization file of <paramref name="chunk"/>. Returns false when there was
    /// nothing to delete, so a redelivered message can safely run again.
    /// </summary>
    Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct);
}
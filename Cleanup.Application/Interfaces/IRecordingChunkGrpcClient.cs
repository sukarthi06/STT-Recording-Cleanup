namespace Cleanup.Application.Interfaces;

public interface IRecordingChunkGrpcClient
{
    /// <summary>
    /// True when the recording is completed and every chunk has both a transcript
    /// and a diarization, so the chunk WAVs are no longer needed.
    /// </summary>
    Task<bool> AreChunksProcessedAsync(RecordingId recordingId, CancellationToken ct);

    /// <summary>Returns every chunk of a recording.</summary>
    Task<IReadOnlyList<RecordingChunk>> GetRecordingChunksAsync(RecordingId recordingId, CancellationToken ct);

    /// <summary>Returns the chunk, or null when the Recording service has no such chunk.</summary>
    Task<RecordingChunk?> GetRecordingChunkAsync(ChunkId chunkId, CancellationToken ct);
}
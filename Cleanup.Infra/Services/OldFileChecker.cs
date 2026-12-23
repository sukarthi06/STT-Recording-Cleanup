namespace Cleanup.Infra.Services;

public sealed class OldFileChecker(IRecordingChunkGrpcClient recordingChunkClient) : IOldFileChecker
{
    public async Task<bool> IsChunkAsync(OldFile file, CancellationToken ct)
    {
        var fileName = Path.GetFileNameWithoutExtension(file.Path);
        if (!Guid.TryParse(fileName, out var id) || id == Guid.Empty)
            return false;

        // Chunks and full recordings share a folder and both have an id as the file name.
        // Only a chunk is found here, so a full recording returns false.
        var chunk = await recordingChunkClient.GetRecordingChunkAsync(ChunkId.Of(id), ct);
        return chunk is not null;
    }
}
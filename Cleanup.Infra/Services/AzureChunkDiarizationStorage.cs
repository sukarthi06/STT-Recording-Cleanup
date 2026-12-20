namespace Cleanup.Infra.Services;

public sealed class AzureChunkDiarizationStorage(
        BlobServiceClient blobServiceClient,
        IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureChunkDiarizationStorage> logger) : IChunkDiarizationStorage
{
    private readonly AzureBlobStorageOptions _options = options.Value;

    // The setting holds only the folder name ("diarization"); the slash is added here.
    private readonly string _chunkDiarizationFolder = $"{options.Value.ChunkDiarizationFolder.Trim('/')}/";

    public async Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct)
    {
        var path = chunk.DiarizationPath;

        if (string.IsNullOrEmpty(path))
        {
            logger.LogWarning(
                "No diarization path for ChunkId: {ChunkId} of RecordingId: {RecordingId}, nothing to delete",
                chunk.ChunkId, chunk.RecordingId);
            return false;
        }

        // The consolidated diarization and the transcripts are in the same container,
        // so both the folder and the file name must match.
        if (!path.StartsWith(_chunkDiarizationFolder, StringComparison.Ordinal)
            || !path.EndsWith($"/{chunk.ChunkId}.json", StringComparison.Ordinal)
            || path.Contains(".."))
            throw new InvalidOperationException(
                $"Refused to delete '{path}' for ChunkId {chunk.ChunkId}: only '{_chunkDiarizationFolder}.../{chunk.ChunkId}.json' can be deleted.");

        var blobClient = blobServiceClient
            .GetBlobContainerClient(_options.TranscriptContainer)
            .GetBlobClient(path);

        var response = await blobClient.DeleteIfExistsAsync(cancellationToken: ct);

        if (response.Value)
        {
            logger.LogInformation(
                "Deleted chunk diarization for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path} at {DeletedAt:O}",
                chunk.RecordingId, chunk.ChunkId, path, DateTimeOffset.UtcNow);
        }
        else
        {
            logger.LogWarning(
                "Chunk diarization not found for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path}, nothing to delete",
                chunk.RecordingId, chunk.ChunkId, path);
        }

        return response.Value;
    }
}
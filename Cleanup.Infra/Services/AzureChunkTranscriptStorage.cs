namespace Cleanup.Infra.Services;

public sealed class AzureChunkTranscriptStorage(
        BlobServiceClient blobServiceClient,
        IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureChunkTranscriptStorage> logger) : IChunkTranscriptStorage
{
    private readonly AzureBlobStorageOptions _options = options.Value;

    // The setting holds only the folder name ("transcripts"); the slash is added here.
    private readonly string _chunkTranscriptFolder = $"{options.Value.ChunkTranscriptFolder.Trim('/')}/";

    public async Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct)
    {
        var path = chunk.TranscriptPath;

        if (string.IsNullOrEmpty(path))
        {
            logger.LogWarning(
                "No transcript path for ChunkId: {ChunkId} of RecordingId: {RecordingId}, nothing to delete",
                chunk.ChunkId, chunk.RecordingId);
            return false;
        }

        // The full transcripts and the diarization files are in the same container,
        // so both the folder and the file name must match.
        if (!path.StartsWith(_chunkTranscriptFolder, StringComparison.Ordinal)
            || !path.EndsWith($"/{chunk.ChunkId}.json", StringComparison.Ordinal)
            || path.Contains(".."))
            throw new InvalidOperationException(
                $"Refused to delete '{path}' for ChunkId {chunk.ChunkId}: only '{_chunkTranscriptFolder}.../{chunk.ChunkId}.json' can be deleted.");

        var blobClient = blobServiceClient
            .GetBlobContainerClient(_options.TranscriptContainer)
            .GetBlobClient(path);

        var response = await blobClient.DeleteIfExistsAsync(cancellationToken: ct);

        if (response.Value)
        {
            logger.LogInformation(
                "Deleted chunk transcript for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path} at {DeletedAt:O}",
                chunk.RecordingId, chunk.ChunkId, path, DateTimeOffset.UtcNow);
        }
        else
        {
            logger.LogWarning(
                "Chunk transcript not found for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path}, nothing to delete",
                chunk.RecordingId, chunk.ChunkId, path);
        }

        return response.Value;
    }
}
namespace Cleanup.Infra.Services;

public sealed class AzureChunkWavStorage(
        BlobServiceClient blobServiceClient,
        IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureChunkWavStorage> logger) : IChunkWavStorage
{
    private readonly AzureBlobStorageOptions _options = options.Value;

    // The setting holds only the folder name ("converts"); the slash is added here.
    private readonly string _chunkWavFolder = $"{options.Value.ChunkWavFolder.Trim('/')}/";

    public async Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct)
    {
        var path = chunk.WavPath;

        if (string.IsNullOrEmpty(path))
        {
            logger.LogWarning(
                "No WAV path for ChunkId: {ChunkId} of RecordingId: {RecordingId}, nothing to delete",
                chunk.ChunkId, chunk.RecordingId);
            return false;
        }

        if (!path.StartsWith(_chunkWavFolder, StringComparison.Ordinal) || path.Contains(".."))
            throw new InvalidOperationException(
                $"Refused to delete '{path}' for ChunkId {chunk.ChunkId}: only files under '{_chunkWavFolder}' can be deleted.");

        var blobClient = blobServiceClient
            .GetBlobContainerClient(_options.SourceContainer)
            .GetBlobClient(path);

        var response = await blobClient.DeleteIfExistsAsync(cancellationToken: ct);

        if (response.Value)
        {
            logger.LogInformation(
                "Deleted chunk WAV for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path} at {DeletedAt:O}",
                chunk.RecordingId, chunk.ChunkId, path, DateTimeOffset.UtcNow);
        }
        else
        {
            logger.LogWarning(
                "Chunk WAV not found for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path}, nothing to delete",
                chunk.RecordingId, chunk.ChunkId, path);
        }

        return response.Value;
    }
}
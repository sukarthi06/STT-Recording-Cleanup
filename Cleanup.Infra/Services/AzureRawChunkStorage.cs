namespace Cleanup.Infra.Services;

public sealed class AzureRawChunkStorage(
        BlobServiceClient blobServiceClient,
        IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureRawChunkStorage> logger) : IRawChunkStorage
{
    private readonly AzureBlobStorageOptions _options = options.Value;

    // The setting holds only the folder name ("captures"); the slash is added here.
    private readonly string _rawChunkFolder = $"{options.Value.RawChunkFolder.Trim('/')}/";

    public async Task<bool> DeleteAsync(RecordingChunk chunk, CancellationToken ct)
    {
        var path = chunk.StoragePath;

        if (string.IsNullOrEmpty(path))
        {
            logger.LogWarning(
                "No raw path for ChunkId: {ChunkId} of RecordingId: {RecordingId}, nothing to delete",
                chunk.ChunkId, chunk.RecordingId);
            return false;
        }

        // The full recording ({recordingId}.raw) is in the same folder,
        // so the file name must also match this chunk's id.
        if (!path.StartsWith(_rawChunkFolder, StringComparison.Ordinal)
            || !path.EndsWith($"/{chunk.ChunkId}.raw", StringComparison.Ordinal)
            || path.Contains(".."))
            throw new InvalidOperationException(
                $"Refused to delete '{path}' for ChunkId {chunk.ChunkId}: only '{_rawChunkFolder}.../{chunk.ChunkId}.raw' can be deleted.");

        var blobClient = blobServiceClient
            .GetBlobContainerClient(_options.SourceContainer)
            .GetBlobClient(path);

        var response = await blobClient.DeleteIfExistsAsync(cancellationToken: ct);

        if (response.Value)
        {
            logger.LogInformation(
                "Deleted raw chunk for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path} at {DeletedAt:O}",
                chunk.RecordingId, chunk.ChunkId, path, DateTimeOffset.UtcNow);
        }
        else
        {
            logger.LogWarning(
                "Raw chunk not found for RecordingId: {RecordingId}, ChunkId: {ChunkId}, Path: {Path}, nothing to delete",
                chunk.RecordingId, chunk.ChunkId, path);
        }

        return response.Value;
    }
}
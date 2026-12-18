namespace Cleanup.Infra.Services;

public sealed class AzureRawAudioStorage(
        BlobServiceClient blobServiceClient,
        IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureRawAudioStorage> logger) : IRawAudioStorage
{
    private readonly AzureBlobStorageOptions _options = options.Value;

    // The setting holds only the folder name ("captures"); the slash is added here.
    private readonly string _rawAudioFolder = $"{options.Value.RawAudioFolder.Trim('/')}/";

    public async Task<bool> DeleteAsync(RecordingSession recording, CancellationToken ct)
    {
        var rawPath = recording.StoragePath;
        var wavPath = recording.WavPath;

        if (string.IsNullOrEmpty(rawPath))
        {
            logger.LogWarning("No raw path for RecordingId: {RecordingId}, nothing to delete", recording.RecordingId);
            return false;
        }

        // The raw chunks are in the same folder, so the file name must be this recording's id.
        if (!rawPath.StartsWith(_rawAudioFolder, StringComparison.Ordinal)
            || !rawPath.EndsWith($"/{recording.RecordingId}.raw", StringComparison.Ordinal)
            || rawPath.Contains(".."))
            throw new InvalidOperationException(
                $"Refused to delete '{rawPath}' for RecordingId {recording.RecordingId}: only '{_rawAudioFolder}.../{recording.RecordingId}.raw' can be deleted.");

        if (string.IsNullOrEmpty(wavPath))
            throw new InvalidOperationException(
                $"RecordingId {recording.RecordingId} has no WAV path, raw audio kept.");

        var rawBlob = blobServiceClient
            .GetBlobContainerClient(_options.SourceContainer)
            .GetBlobClient(rawPath);

        if (!await rawBlob.ExistsAsync(ct))
        {
            logger.LogWarning(
                "Raw audio not found for RecordingId: {RecordingId}, Path: {Path}, nothing to delete",
                recording.RecordingId, rawPath);
            return false;
        }

        var wavBlob = blobServiceClient
            .GetBlobContainerClient(_options.WavContainer)
            .GetBlobClient(wavPath);

        if (!await wavBlob.ExistsAsync(ct))
            throw new InvalidOperationException(
                $"WAV '{wavPath}' for RecordingId {recording.RecordingId} not found, raw audio kept.");

        // A 32-bit raw file becomes a 16-bit WAV, so a good WAV is at least half the raw size.
        var rawLength = (await rawBlob.GetPropertiesAsync(cancellationToken: ct)).Value.ContentLength;
        var wavLength = (await wavBlob.GetPropertiesAsync(cancellationToken: ct)).Value.ContentLength;

        if (wavLength < rawLength / 2)
            throw new InvalidOperationException(
                $"WAV for RecordingId {recording.RecordingId} is {wavLength} bytes, expected at least {rawLength / 2}; raw audio kept.");

        var response = await rawBlob.DeleteIfExistsAsync(cancellationToken: ct);

        if (response.Value)
        {
            logger.LogInformation(
                "Deleted raw audio for RecordingId: {RecordingId}, Path: {Path} at {DeletedAt:O}",
                recording.RecordingId, rawPath, DateTimeOffset.UtcNow);
        }

        return response.Value;
    }
}
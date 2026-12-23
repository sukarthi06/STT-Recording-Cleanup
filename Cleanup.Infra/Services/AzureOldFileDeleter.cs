namespace Cleanup.Infra.Services;

public sealed class AzureOldFileDeleter(
        BlobServiceClient blobServiceClient,
        ILogger<AzureOldFileDeleter> logger) : IOldFileDeleter
{
    public async Task<bool> DeleteAsync(OldFile file, CancellationToken ct)
    {
        var response = await blobServiceClient
            .GetBlobContainerClient(file.Container)
            .GetBlobClient(file.Path)
            .DeleteIfExistsAsync(cancellationToken: ct);

        if (response.Value)
        {
            logger.LogInformation(
                "Deleted old file from Container: {Container}, Path: {Path}, CreatedOn: {CreatedOn:O} at {DeletedAt:O}",
                file.Container, file.Path, file.CreatedOn, DateTimeOffset.UtcNow);
        }
        else
        {
            logger.LogWarning(
                "Old file not found in Container: {Container}, Path: {Path}, nothing to delete",
                file.Container, file.Path);
        }

        return response.Value;
    }
}
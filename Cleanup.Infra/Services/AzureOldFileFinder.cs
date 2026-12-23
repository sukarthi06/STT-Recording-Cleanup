using System.Runtime.CompilerServices;
using Azure.Storage.Blobs.Models;

namespace Cleanup.Infra.Services;

public sealed class AzureOldFileFinder(
        BlobServiceClient blobServiceClient,
        IOptions<AzureBlobStorageOptions> options,
        ILogger<AzureOldFileFinder> logger) : IOldFileFinder
{
    private readonly AzureBlobStorageOptions _options = options.Value;

    public async IAsyncEnumerable<OldFile> FindAsync(
        DateTimeOffset createdBefore, [EnumeratorCancellation] CancellationToken ct)
    {
        (string Container, string Folder)[] locations =
        [
            (_options.SourceContainer, _options.RawChunkFolder),
            (_options.SourceContainer, _options.ChunkWavFolder),
            (_options.TranscriptContainer, _options.ChunkTranscriptFolder),
            (_options.TranscriptContainer, _options.ChunkDiarizationFolder)
        ];

        foreach (var (container, folder) in locations)
        {
            // The slash keeps similar folder names out of the results.
            var prefix = $"{folder.Trim('/')}/";
            var containerClient = blobServiceClient.GetBlobContainerClient(container);

            if (!await containerClient.ExistsAsync(ct))
            {
                logger.LogWarning("Container {Container} not found, folder {Folder} skipped", container, folder);
                continue;
            }

            await foreach (var blob in containerClient.GetBlobsAsync(
                BlobTraits.None, BlobStates.None, prefix, ct))
            {
                if (blob.Properties.CreatedOn is { } createdOn && createdOn <= createdBefore)
                    yield return new OldFile(container, folder, blob.Name, createdOn);
            }
        }
    }
}
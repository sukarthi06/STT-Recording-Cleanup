namespace Cleanup.Infra.Services;

public sealed class AzureBlobStorageOptions
{
    public const string SectionName = "Azure";
    public required string SourceContainer { get; init; }

    /// <summary>Folder name of the chunk WAVs. Only files in this folder may be deleted.</summary>
    public required string ChunkWavFolder { get; init; }
}
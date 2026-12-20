namespace Cleanup.Infra.Services;

public sealed class AzureBlobStorageOptions
{
    public const string SectionName = "Azure";
    public required string SourceContainer { get; init; }

    /// <summary>Folder name of the chunk WAVs. Only files in this folder may be deleted.</summary>
    public required string ChunkWavFolder { get; init; }

    /// <summary>Folder name of the raw chunks. Only chunk files in this folder may be deleted.</summary>
    public required string RawChunkFolder { get; init; }

    /// <summary>Folder name of the full raw recordings. Only "{recordingId}.raw" files in it may be deleted.</summary>
    public required string RawAudioFolder { get; init; }

    /// <summary>Container of the full WAVs, checked before a raw recording is deleted.</summary>
    public required string WavContainer { get; init; }

    /// <summary>Container of the transcript and diarization files.</summary>
    public required string TranscriptContainer { get; init; }

    /// <summary>Folder name of the chunk transcripts. Only "{chunkId}.json" files in it may be deleted.</summary>
    public required string ChunkTranscriptFolder { get; init; }

    /// <summary>Folder name of the chunk diarizations. Only "{chunkId}.json" files in it may be deleted.</summary>
    public required string ChunkDiarizationFolder { get; init; }
}
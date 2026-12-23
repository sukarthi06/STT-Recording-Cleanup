namespace Cleanup.Infra.Grpc;

public sealed class RecordingChunkGrpcClient(
    RecordingChunkService.RecordingChunkServiceClient grpcClient,
    RecordingChunkMapper mapper) : IRecordingChunkGrpcClient
{
    // Maximum time for a single gRPC call, including retries. The overall wait for chunks is set in app settings.
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(30);

    public async Task<bool> AreChunksProcessedAsync(RecordingId recordingId, CancellationToken ct)
    {
        // The server checks transcripts as well as diarization in this call.
        var response = await grpcClient.IsChunksReadyForConsolidateDiarizationAsync(
            new IsChunksDiarizationReadyRequest { RecordingId = recordingId.ToString() },
            deadline: DateTime.UtcNow.Add(CallTimeout),
            cancellationToken: ct);

        return response.IsSuccess;
    }

    public async Task<IReadOnlyList<RecordingChunk>> GetRecordingChunksAsync(RecordingId recordingId, CancellationToken ct)
    {
        var response = await grpcClient.GetRecordingChunksAsync(
            new GetRecordingChunksRequest { RecordingId = recordingId.ToString() },
            deadline: DateTime.UtcNow.Add(CallTimeout),
            cancellationToken: ct);

        return mapper.ToDomainList(response.RecordingChunks);
    }

    public async Task<RecordingChunk?> GetRecordingChunkAsync(ChunkId chunkId, CancellationToken ct)
    {
        var response = await grpcClient.GetRecordingChunkAsync(
            new GetRecordingChunkRequest { ChunkId = chunkId.ToString() },
            deadline: DateTime.UtcNow.Add(CallTimeout),
            cancellationToken: ct);

        return response.RecordingChunk is null
            ? null
            : mapper.ToDomain(response.RecordingChunk);
    }
}
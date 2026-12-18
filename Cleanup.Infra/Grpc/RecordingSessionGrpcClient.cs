namespace Cleanup.Infra.Grpc;

public sealed class RecordingSessionGrpcClient(
    RecordingService.RecordingServiceClient grpcClient,
    RecordingSessionMapper mapper) : IRecordingSessionGrpcClient
{
    // Maximum time for a single gRPC call, including retries.
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(30);

    public async Task<RecordingSession?> GetRecordingSessionAsync(RecordingId recordingId, CancellationToken ct)
    {
        var response = await grpcClient.GetRecordingSessionAsync(
            new GetRecordingSessionRequest { RecordingId = recordingId.ToString() },
            deadline: DateTime.UtcNow.Add(CallTimeout),
            cancellationToken: ct);

        return response.RecordingSession is null
            ? null
            : mapper.ToDomain(response.RecordingSession);
    }
}
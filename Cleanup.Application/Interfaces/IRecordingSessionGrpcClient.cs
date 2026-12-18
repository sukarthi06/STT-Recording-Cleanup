namespace Cleanup.Application.Interfaces;

public interface IRecordingSessionGrpcClient
{
    /// <summary>Returns the recording, or null when the Recording service has no such recording.</summary>
    Task<RecordingSession?> GetRecordingSessionAsync(RecordingId recordingId, CancellationToken ct);
}
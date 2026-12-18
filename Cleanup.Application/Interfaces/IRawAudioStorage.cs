namespace Cleanup.Application.Interfaces;

public interface IRawAudioStorage
{
    /// <summary>
    /// Deletes the raw audio file of <paramref name="recording"/> once its WAV is confirmed.
    /// Returns false when there was nothing to delete, so a redelivered message can safely run again.
    /// Throws when the WAV can't be confirmed, so the raw file is kept.
    /// </summary>
    Task<bool> DeleteAsync(RecordingSession recording, CancellationToken ct);
}
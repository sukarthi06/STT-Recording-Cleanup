namespace Cleanup.Worker;

public class RawAudioCleanupWorker(
    IRawAudioConversionCompletedConsumer messageConsumer,
    IServiceScopeFactory scopeFactory,
    ILogger<RawAudioCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        messageConsumer.MessageReceived += async consumed =>
        {
            try
            {
                var recordingId = RecordingId.Of(consumed.Payload.RecordingId);

                var cleaned = await DeleteRawAudioAsync(recordingId, stoppingToken);
                if (!cleaned)
                {
                    await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
                    return;
                }

                await messageConsumer.AcknowledgeAsync(consumed.DeliveryTag, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process raw audio cleanup message with RecordingId: {RecordingId} " +
                    "delivery tag {DeliveryTag}",
                    consumed.Payload.RecordingId, consumed.DeliveryTag);
                await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
            }
        };
        await messageConsumer.StartConsumingAsync(stoppingToken);
    }

    /// <summary>
    /// Deletes the raw audio once its WAV is confirmed. Returns false when the raw audio
    /// was kept because something could not be confirmed.
    /// </summary>
    private async Task<bool> DeleteRawAudioAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var recordingSessionClient = scope.ServiceProvider.GetRequiredService<IRecordingSessionGrpcClient>();
        var rawAudioStorage = scope.ServiceProvider.GetRequiredService<IRawAudioStorage>();

        var recording = await recordingSessionClient.GetRecordingSessionAsync(recordingId, cancellationToken);
        if (recording is null)
        {
            logger.LogWarning("RecordingId: {RecordingId} not found, raw audio was not deleted", recordingId);
            return false;
        }

        try
        {
            // False only means there was nothing left to delete, which still counts as done.
            await rawAudioStorage.DeleteAsync(recording, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(ex, "Raw audio kept for RecordingId: {RecordingId}", recordingId);
            return false;
        }

        logger.LogInformation("Raw audio cleanup completed for RecordingId: {RecordingId}", recordingId);
        return true;
    }
}
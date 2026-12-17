namespace Cleanup.Worker;

public class RawChunkCleanupWorker(
    IRawChunkConversionCompletedConsumer messageConsumer,
    IServiceScopeFactory scopeFactory,
    IOptions<ChunkWavCleanupWaitOptions> waitOptions,
    ILogger<RawChunkCleanupWorker> logger) : BackgroundService
{
    private readonly TimeSpan _pollInterval = TimeSpan.FromSeconds(waitOptions.Value.PollIntervalSeconds);
    private readonly TimeSpan _maxWait = TimeSpan.FromMinutes(waitOptions.Value.MaxWaitMinutes); // < RabbitMQ's 30-min ack timeout

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        messageConsumer.MessageReceived += async consumed =>
        {
            try
            {
                var recordingId = RecordingId.Of(consumed.Payload.RecordingId);

                var isReady = await WaitUntilReadyAsync(recordingId, stoppingToken);
                if (!isReady)
                {
                    logger.LogWarning("Gave up waiting for chunks of RecordingId: {RecordingId}, raw chunks were not deleted", recordingId);
                    await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
                    return;
                }

                var cleaned = await DeleteRawChunksAsync(recordingId, stoppingToken);
                if (!cleaned)
                {
                    await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
                    return;
                }

                await messageConsumer.AcknowledgeAsync(consumed.DeliveryTag, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process raw chunk cleanup message with RecordingId: {RecordingId} " +
                    "delivery tag {DeliveryTag}",
                    consumed.Payload.RecordingId, consumed.DeliveryTag);
                await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
            }
        };
        await messageConsumer.StartConsumingAsync(stoppingToken);
    }

    private async Task<bool> AreChunksProcessedAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var recordingChunkClient = scope.ServiceProvider.GetRequiredService<IRecordingChunkGrpcClient>();

        try
        {
            return await recordingChunkClient.AreChunksProcessedAsync(recordingId, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // A failed check counts as "not ready", so a short outage does not lose the message.
            logger.LogWarning(ex, "Readiness check failed for RecordingId: {RecordingId}", recordingId);
            return false;
        }
    }

    /// <summary>
    /// Polls until every chunk has a transcript AND diarization, or MaxWait passes.
    /// A raw chunk is also read as overlap for the next chunk, so none may be deleted earlier.
    /// </summary>
    private async Task<bool> WaitUntilReadyAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + _maxWait;
        var attempt = 0;

        while (true)
        {
            attempt++;
            if (await AreChunksProcessedAsync(recordingId, cancellationToken))
            {
                logger.LogInformation("RecordingId {RecordingId} ready for raw chunk cleanup after {Attempts} check(s)",
                    recordingId, attempt);
                return true;
            }

            if (DateTime.UtcNow >= deadline)
                return false;

            logger.LogInformation("RecordingId {RecordingId} not ready yet (check {Attempt}); retrying in {Delay}s",
                recordingId, attempt, _pollInterval.TotalSeconds);
            await Task.Delay(_pollInterval, cancellationToken);
        }
    }

    private async Task<bool> DeleteRawChunksAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var recordingChunkClient = scope.ServiceProvider.GetRequiredService<IRecordingChunkGrpcClient>();
        var rawChunkStorage = scope.ServiceProvider.GetRequiredService<IRawChunkStorage>();

        var chunks = await recordingChunkClient.GetRecordingChunksAsync(recordingId, cancellationToken);

        var failedChunks = await DeleteEachAsync(rawChunkStorage, chunks, cancellationToken);
        if (failedChunks.Count > 0)
        {
            logger.LogWarning("Retrying {FailedCount} raw chunk(s) of RecordingId: {RecordingId}",
                failedChunks.Count, recordingId);
            failedChunks = await DeleteEachAsync(rawChunkStorage, failedChunks, cancellationToken);
        }

        if (failedChunks.Count > 0)
        {
            logger.LogError("Raw chunk cleanup incomplete for RecordingId: {RecordingId}, {FailedCount} of {ChunkCount} chunk(s) failed",
                recordingId, failedChunks.Count, chunks.Count);
            return false;
        }

        logger.LogInformation("Raw chunk cleanup completed for RecordingId: {RecordingId}, {ChunkCount} chunk(s)",
            recordingId, chunks.Count);
        return true;
    }

    /// <summary>Tries every chunk, so one failure does not stop the others. Returns the chunks that failed.</summary>
    private async Task<List<RecordingChunk>> DeleteEachAsync(
        IRawChunkStorage rawChunkStorage, IReadOnlyList<RecordingChunk> chunks, CancellationToken cancellationToken)
    {
        var failedChunks = new List<RecordingChunk>();

        foreach (var chunk in chunks)
        {
            try
            {
                await rawChunkStorage.DeleteAsync(chunk, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Failed to delete raw chunk for RecordingId: {RecordingId}, ChunkId: {ChunkId}",
                    chunk.RecordingId, chunk.ChunkId);
                failedChunks.Add(chunk);
            }
        }

        return failedChunks;
    }
}
namespace Cleanup.Worker;

public class ChunkTranscriptCleanupWorker(
    IChunkTranscriptDiarizationReadyConsumer messageConsumer,
    IServiceScopeFactory scopeFactory,
    ILogger<ChunkTranscriptCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        messageConsumer.MessageReceived += async consumed =>
        {
            try
            {
                var recordingId = RecordingId.Of(consumed.Payload.RecordingId);

                var cleaned = await DeleteChunkTranscriptsAsync(recordingId, stoppingToken);
                if (!cleaned)
                {
                    await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
                    return;
                }

                await messageConsumer.AcknowledgeAsync(consumed.DeliveryTag, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process chunk transcript cleanup message with RecordingId: {RecordingId} " +
                    "delivery tag {DeliveryTag}",
                    consumed.Payload.RecordingId, consumed.DeliveryTag);
                await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
            }
        };
        await messageConsumer.StartConsumingAsync(stoppingToken);
    }

    private async Task<bool> DeleteChunkTranscriptsAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var recordingChunkClient = scope.ServiceProvider.GetRequiredService<IRecordingChunkGrpcClient>();
        var chunkTranscriptStorage = scope.ServiceProvider.GetRequiredService<IChunkTranscriptStorage>();

        var chunks = await recordingChunkClient.GetRecordingChunksAsync(recordingId, cancellationToken);

        var failedChunks = await DeleteEachAsync(chunkTranscriptStorage, chunks, cancellationToken);
        if (failedChunks.Count > 0)
        {
            logger.LogWarning("Retrying {FailedCount} chunk transcript(s) of RecordingId: {RecordingId}",
                failedChunks.Count, recordingId);
            failedChunks = await DeleteEachAsync(chunkTranscriptStorage, failedChunks, cancellationToken);
        }

        if (failedChunks.Count > 0)
        {
            logger.LogError("Chunk transcript cleanup incomplete for RecordingId: {RecordingId}, {FailedCount} of {ChunkCount} chunk(s) failed",
                recordingId, failedChunks.Count, chunks.Count);
            return false;
        }

        logger.LogInformation("Chunk transcript cleanup completed for RecordingId: {RecordingId}, {ChunkCount} chunk(s)",
            recordingId, chunks.Count);
        return true;
    }

    /// <summary>Tries every chunk, so one failure does not stop the others. Returns the chunks that failed.</summary>
    private async Task<List<RecordingChunk>> DeleteEachAsync(
        IChunkTranscriptStorage chunkTranscriptStorage, IReadOnlyList<RecordingChunk> chunks, CancellationToken cancellationToken)
    {
        var failedChunks = new List<RecordingChunk>();

        foreach (var chunk in chunks)
        {
            try
            {
                await chunkTranscriptStorage.DeleteAsync(chunk, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Failed to delete chunk transcript for RecordingId: {RecordingId}, ChunkId: {ChunkId}",
                    chunk.RecordingId, chunk.ChunkId);
                failedChunks.Add(chunk);
            }
        }

        return failedChunks;
    }
}
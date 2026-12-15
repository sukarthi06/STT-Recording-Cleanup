using Cleanup.Application.Interfaces;
using Cleanup.Domain.Entities;
using Cleanup.Domain.ValueObjects;
using Cleanup.Worker.Common;
using Microsoft.Extensions.Options;

namespace Cleanup.Worker;

public class ChunkWavCleanupWorker(
    IWavConversionCompletedConsumer messageConsumer,
    IServiceScopeFactory scopeFactory,
    IOptions<ChunkWavCleanupWaitOptions> waitOptions,
    ILogger<ChunkWavCleanupWorker> logger) : BackgroundService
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
                    logger.LogWarning("Gave up waiting for chunks of RecordingId: {RecordingId}, chunk WAVs were not deleted", recordingId);
                    await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
                    return;
                }

                var cleaned = await DeleteChunkWavsAsync(recordingId, stoppingToken);
                if (!cleaned)
                {
                    await messageConsumer.RejectAsync(consumed.DeliveryTag, stoppingToken);
                    return;
                }

                await messageConsumer.AcknowledgeAsync(consumed.DeliveryTag, stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to process chunk WAV cleanup message with RecordingId: {RecordingId} " +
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

    /// <summary>Polls until every chunk has a transcript AND diarization, or MaxWait passes.</summary>
    private async Task<bool> WaitUntilReadyAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        var deadline = DateTime.UtcNow + _maxWait;
        var attempt = 0;

        while (true)
        {
            attempt++;
            if (await AreChunksProcessedAsync(recordingId, cancellationToken))
            {
                logger.LogInformation("RecordingId {RecordingId} ready for chunk WAV cleanup after {Attempts} check(s)",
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

    private async Task<bool> DeleteChunkWavsAsync(RecordingId recordingId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var recordingChunkClient = scope.ServiceProvider.GetRequiredService<IRecordingChunkGrpcClient>();
        var chunkWavStorage = scope.ServiceProvider.GetRequiredService<IChunkWavStorage>();

        var chunks = await recordingChunkClient.GetRecordingChunksAsync(recordingId, cancellationToken);

        var failedChunks = await DeleteEachAsync(chunkWavStorage, chunks, cancellationToken);
        if (failedChunks.Count > 0)
        {
            logger.LogWarning("Retrying {FailedCount} chunk WAV(s) of RecordingId: {RecordingId}",
                failedChunks.Count, recordingId);
            failedChunks = await DeleteEachAsync(chunkWavStorage, failedChunks, cancellationToken);
        }

        if (failedChunks.Count > 0)
        {
            logger.LogError("Chunk WAV cleanup incomplete for RecordingId: {RecordingId}, {FailedCount} of {ChunkCount} chunk(s) failed",
                recordingId, failedChunks.Count, chunks.Count);
            return false;
        }

        logger.LogInformation("Chunk WAV cleanup completed for RecordingId: {RecordingId}, {ChunkCount} chunk(s)",
            recordingId, chunks.Count);
        return true;
    }

    /// <summary>Tries every chunk, so one failure does not stop the others. Returns the chunks that failed.</summary>
    private async Task<List<RecordingChunk>> DeleteEachAsync(
        IChunkWavStorage chunkWavStorage, IReadOnlyList<RecordingChunk> chunks, CancellationToken cancellationToken)
    {
        var failedChunks = new List<RecordingChunk>();

        foreach (var chunk in chunks)
        {
            try
            {
                await chunkWavStorage.DeleteAsync(chunk, cancellationToken);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Failed to delete chunk WAV for RecordingId: {RecordingId}, ChunkId: {ChunkId}",
                    chunk.RecordingId, chunk.ChunkId);
                failedChunks.Add(chunk);
            }
        }

        return failedChunks;
    }
}
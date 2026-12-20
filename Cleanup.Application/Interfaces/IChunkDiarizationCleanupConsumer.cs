namespace Cleanup.Application.Interfaces;

/// <summary>
/// Consumes diarization.ready messages for chunk diarization cleanup. The subscriber
/// decides when to acknowledge or reject each one.
/// </summary>
public interface IChunkDiarizationCleanupConsumer
{
    event Func<ChunkDiarizationCleanupConsumedMessage, Task>? MessageReceived;

    Task StartConsumingAsync(CancellationToken ct);
    Task AcknowledgeAsync(ulong deliveryTag, CancellationToken ct);
    Task RejectAsync(ulong deliveryTag, CancellationToken ct);
}

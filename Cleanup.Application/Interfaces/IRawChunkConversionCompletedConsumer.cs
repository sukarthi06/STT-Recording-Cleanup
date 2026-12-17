namespace Cleanup.Application.Interfaces;

/// <summary>
/// Consumes wavconversion.completed messages for raw chunk cleanup. The subscriber
/// decides when to acknowledge or reject each one.
/// </summary>
public interface IRawChunkConversionCompletedConsumer
{
    event Func<RawChunkCleanupConsumedMessage, Task>? MessageReceived;

    Task StartConsumingAsync(CancellationToken ct);
    Task AcknowledgeAsync(ulong deliveryTag, CancellationToken ct);
    Task RejectAsync(ulong deliveryTag, CancellationToken ct);
}
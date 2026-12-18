namespace Cleanup.Application.Interfaces;

/// <summary>
/// Consumes wavconversion.completed messages for raw audio cleanup. The subscriber
/// decides when to acknowledge or reject each one.
/// </summary>
public interface IRawAudioConversionCompletedConsumer
{
    event Func<RawAudioCleanupConsumedMessage, Task>? MessageReceived;

    Task StartConsumingAsync(CancellationToken ct);
    Task AcknowledgeAsync(ulong deliveryTag, CancellationToken ct);
    Task RejectAsync(ulong deliveryTag, CancellationToken ct);
}
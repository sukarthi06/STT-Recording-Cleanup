namespace Cleanup.Application.Interfaces;

/// <summary>
/// Consumes wavconversion.completed messages. The subscriber decides when to
/// acknowledge or reject each one.
/// </summary>
public interface IWavConversionCompletedConsumer
{
    event Func<WavConversionConsumedMessage, Task>? MessageReceived;

    Task StartConsumingAsync(CancellationToken ct);
    Task AcknowledgeAsync(ulong deliveryTag, CancellationToken ct);
    Task RejectAsync(ulong deliveryTag, CancellationToken ct);
}
using System.Text;

namespace Cleanup.Infra.Services;

/// <summary>
/// Consumes "diarization.ready" (published by SpeakerService when the consolidated diarization is saved)
/// for chunk transcript cleanup. Own connection + channel, so a long cleanup wait never blocks another queue.
/// </summary>
public class RabbitMqChunkTranscriptDiarizationReadyConsumer(
        IConnection connection,
        IChannel channel,
        ILogger<RabbitMqChunkTranscriptDiarizationReadyConsumer> logger) : IChunkTranscriptDiarizationReadyConsumer, IAsyncDisposable
{
    // Shared fanout exchange owned by SpeakerService - must match its declaration exactly.
    private const string ExchangeName = "diarization.ready";

    // The chunk transcript worker's own queue on that exchange.
    private const string QueueName = "diarization.ready.chunk-transcript-cleanup-service";

    private string? _consumerTag;

    public event Func<ChunkTranscriptCleanupConsumedMessage, Task>? MessageReceived;

    public static async Task<RabbitMqChunkTranscriptDiarizationReadyConsumer> CreateAsync(
        IConfiguration config,
        ILogger<RabbitMqChunkTranscriptDiarizationReadyConsumer> logger)
    {
        var host = config["RabbitMQ:Host"] ?? throw new InvalidOperationException("Configuration value 'RabbitMQ:Host' is missing.");
        var port = int.Parse(config["RabbitMQ:Port"] ?? "5672");
        var virtualHost = config["RabbitMQ:VirtualHost"];
        virtualHost = string.IsNullOrWhiteSpace(virtualHost) ? "/" : virtualHost;
        var prefetchCount = ushort.Parse(config["RabbitMQ:ChunkTranscriptCleanup:PrefetchCount"] ?? "1");

        try
        {
            var factory = new ConnectionFactory
            {
                HostName = host,
                Port = port,
                VirtualHost = virtualHost,
                UserName = config["RabbitMQ:Username"]
                    ?? throw new InvalidOperationException("Configuration value 'RabbitMQ:Username' is missing."),
                Password = config["RabbitMQ:Password"]
                    ?? throw new InvalidOperationException("Configuration value 'RabbitMQ:Password' is missing."),
                ConsumerDispatchConcurrency = prefetchCount
            };

            if (port == 5671)
            {
                factory.Ssl = new SslOption { Enabled = true, ServerName = host };
            }

            var connection = await factory.CreateConnectionAsync();
            var channel = await connection.CreateChannelAsync();

            await channel.ExchangeDeclareAsync(
                exchange: ExchangeName,
                type: ExchangeType.Fanout,
                durable: true,
                autoDelete: false);

            await channel.QueueDeclareAsync(
                queue: QueueName,
                durable: true,
                exclusive: false,
                autoDelete: false);

            await channel.QueueBindAsync(
                queue: QueueName,
                exchange: ExchangeName,
                routingKey: string.Empty);

            // Recordings handled at the same time: each handler may wait minutes for the full transcript.
            await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: prefetchCount, global: false);

            logger.LogInformation(
                "Connected to RabbitMQ at {Host}:{Port}, bound queue '{Queue}' to exchange '{Exchange}' (prefetch/concurrency: {Prefetch})",
                host, port, QueueName, ExchangeName, prefetchCount);

            return new RabbitMqChunkTranscriptDiarizationReadyConsumer(connection, channel, logger);
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex,
                "Failed to connect to RabbitMQ at {Host}:{Port} for queue '{Queue}'",
                host, port, QueueName);
            throw;
        }
    }

    public Task StartConsumingAsync(CancellationToken ct)
    {
        var consumer = new AsyncEventingBasicConsumer(channel);

        consumer.ReceivedAsync += async (_, ea) =>
        {
            try
            {
                logger.LogInformation("Received message from queue '{Queue}', delivery tag {Tag}",
                    QueueName, ea.DeliveryTag);

                var json = Encoding.UTF8.GetString(ea.Body.Span);
                var payload = JsonSerializer.Deserialize<DiarizationReadyMessage>(json)
                    ?? throw new InvalidOperationException($"Deserialized {nameof(DiarizationReadyMessage)} was null.");

                if (MessageReceived is not null)
                {
                    await MessageReceived.Invoke(new ChunkTranscriptCleanupConsumedMessage(payload, ea.DeliveryTag));
                }
                else
                {
                    logger.LogWarning("No subscriber on queue '{Queue}' - message stays unacked.", QueueName);
                }
            }
            catch (Exception ex)
            {
                logger.LogError(ex,
                    "Failed to receive message from queue '{Queue}', delivery tag {Tag}. Rejecting without requeue.",
                    QueueName, ea.DeliveryTag);

                await RejectAsync(ea.DeliveryTag, ct);
            }
        };

        return Task.Run(async () =>
        {
            _consumerTag = await channel.BasicConsumeAsync(
                queue: QueueName,
                autoAck: false,
                consumer: consumer,
                cancellationToken: ct);

            logger.LogInformation("Started consuming queue '{Queue}' with tag {Tag}", QueueName, _consumerTag);
        }, ct);
    }

    public async Task AcknowledgeAsync(ulong deliveryTag, CancellationToken ct)
    {
        await channel.BasicAckAsync(deliveryTag, multiple: false, cancellationToken: ct);
        logger.LogInformation("Acked delivery tag {Tag} on queue '{Queue}'", deliveryTag, QueueName);
    }

    public async Task RejectAsync(ulong deliveryTag, CancellationToken ct)
    {
        await channel.BasicNackAsync(deliveryTag, multiple: false, requeue: false, cancellationToken: ct);
        logger.LogWarning("Nacked delivery tag {Tag} on queue '{Queue}' (no requeue)", deliveryTag, QueueName);
    }

    public async ValueTask DisposeAsync()
    {
        if (_consumerTag is not null)
        {
            await channel.BasicCancelAsync(_consumerTag);
        }

        await channel.CloseAsync();
        await connection.CloseAsync();
    }
}
namespace Cleanup.Worker.Common;

public sealed class ChunkWavCleanupWaitOptions
{
    public const string SectionName = "ChunkWavCleanupWait";

    /// <summary>How often to ask whether every chunk of the recording is processed.</summary>
    public int PollIntervalSeconds { get; init; } = 3;

    /// <summary>How long to wait before giving up. Must stay below RabbitMQ's 30-minute ack timeout.</summary>
    public int MaxWaitMinutes { get; init; } = 5;
}
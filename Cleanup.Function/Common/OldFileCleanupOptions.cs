namespace Cleanup.Function.Common;

public sealed class OldFileCleanupOptions
{
    public const string SectionName = "Cleanup";

    /// <summary>Chunk files this many days old, or older, are deleted.</summary>
    public int MinimumAgeDays { get; init; }
}
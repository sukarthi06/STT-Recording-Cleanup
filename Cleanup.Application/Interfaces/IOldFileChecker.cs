namespace Cleanup.Application.Interfaces;

public interface IOldFileChecker
{
    /// <summary>True when the file is a chunk. False for a full recording or an unknown file.</summary>
    Task<bool> IsChunkAsync(OldFile file, CancellationToken ct);
}
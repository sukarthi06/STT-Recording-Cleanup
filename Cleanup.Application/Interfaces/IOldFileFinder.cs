namespace Cleanup.Application.Interfaces;

public interface IOldFileFinder
{
    /// <summary>Lists the files in the chunk folders created at or before the given time. Deletes nothing.</summary>
    IAsyncEnumerable<OldFile> FindAsync(DateTimeOffset createdBefore, CancellationToken ct);
}
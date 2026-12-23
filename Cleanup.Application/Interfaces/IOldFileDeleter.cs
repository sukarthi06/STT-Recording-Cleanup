namespace Cleanup.Application.Interfaces;

public interface IOldFileDeleter
{
    /// <summary>Deletes the file. Returns false when it was already gone.</summary>
    Task<bool> DeleteAsync(OldFile file, CancellationToken ct);
}
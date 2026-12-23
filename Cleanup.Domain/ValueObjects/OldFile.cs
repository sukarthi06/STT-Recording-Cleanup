namespace Cleanup.Domain.ValueObjects;

/// <summary>A chunk file that is old enough to be checked for cleanup.</summary>
public record OldFile(string Container, string Folder, string Path, DateTimeOffset CreatedOn);
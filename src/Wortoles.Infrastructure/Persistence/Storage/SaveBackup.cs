namespace Wortoles.Infrastructure.Persistence.Storage;

/// <summary>A copy of a save the editor made before overwriting it: its file, when it was made, and its size in bytes.</summary>
public sealed record SaveBackup(string Path, DateTime Time, long Size);
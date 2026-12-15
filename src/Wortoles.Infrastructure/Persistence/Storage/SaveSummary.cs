namespace Wortoles.Infrastructure.Persistence.Storage;

/// <summary>What the game shows in its load list, read from the small header section only.</summary>
public sealed record SaveSummary(
    string Path,
    string GameName,
    string? Place,
    string? Region,
    TimeSpan PlayTime,
    DateTime? SavedAt,
    bool Coop,
    string? TroopName,
    int UnitCount,
    double GameSeconds,
    long Size = 0,
    int Backups = 0)
{
    public string FileName => System.IO.Path.GetFileName(Path);

    public bool HasBackups => Backups > 0;
}
using System.Globalization;

using Wortoles.App.Converters;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Services;

/// <summary>One line of the restore dialog: what a backup holds, told apart from the others and from the open save. <see cref="Backup"/> is null for the open save itself.</summary>
public sealed record BackupChoice(SaveBackup? Backup, string Title, string Detail, string? Change)
{
    private static readonly FileSizeConverter Size = new();

    /// <summary>The detail and, under it, how it differs from the open save.</summary>
    public string Subtitle => Change is null ? Detail : Detail + "\n" + Change;

    public static BackupChoice Open(SaveSummary? open) => new(null, "Open save now", Facts(open), null);

    public static BackupChoice For(BackupEntry entry, SaveSummary? open) => new(
        entry.Backup,
        $"Backed up {entry.Backup.Time:dd-MM-yyyy HH:mm} · {Size.Convert(entry.Backup.Size, typeof(string), null, CultureInfo.CurrentCulture)}",
        Facts(entry.Summary),
        entry.SameAsOpenFile ? "Same as the open save" : Compare(entry.Summary, open));

    /// <summary>The header facts the game's own load list shows.</summary>
    private static string Facts(SaveSummary? s)
    {
        if (s is null)
        {
            return "Header unreadable";
        }

        List<string> parts = [];
        if (s.SavedAt is { } saved)
        {
            parts.Add($"Game saved {saved:dd-MM-yyyy HH:mm}");
        }

        parts.Add($"{Hours(s.PlayTime)} played");
        if (s.Place is not null)
        {
            parts.Add(s.Place);
        }

        parts.Add($"{s.UnitCount} units");
        return string.Join(" · ", parts);
    }

    /// <summary>What the header says changed since the open save; null when it says nothing (the editor never rewrites the header).</summary>
    private static string? Compare(SaveSummary? backup, SaveSummary? open)
    {
        if (backup is null || open is null)
        {
            return null;
        }

        List<string> parts = [];
        TimeSpan played = backup.PlayTime - open.PlayTime;
        if (played.Duration() >= TimeSpan.FromMinutes(1))
        {
            parts.Add($"{(played < TimeSpan.Zero ? "-" : "+")}{Hours(played.Duration())} played");
        }

        if (backup.UnitCount != open.UnitCount)
        {
            parts.Add($"{backup.UnitCount - open.UnitCount:+0;-0} units");
        }

        return parts.Count == 0 ? null : "Compared to the open save: " + string.Join(", ", parts);
    }

    internal static string Hours(TimeSpan t) => $"{(int)t.TotalHours}h{t.Minutes:00}";
}
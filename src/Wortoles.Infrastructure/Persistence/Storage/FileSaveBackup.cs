using System.Globalization;

namespace Wortoles.Infrastructure.Persistence.Storage;

/// <summary>Writes <c>backups/&lt;file&gt;.&lt;yyyyMMdd-HHmmss&gt;.bak</c> next to the save.</summary>
public sealed class FileSaveBackup(TimeProvider time) : ISaveBackup
{
    private const string Stamp = "yyyyMMdd-HHmmss";

    /// <summary>The folder that holds the backups of a save, whether it exists yet or not.</summary>
    public static string FolderOf(string savePath) => Path.Combine(Path.GetDirectoryName(savePath)!, "backups");

    public void Create(string savePath, byte[] original)
    {
        string backups = FolderOf(savePath);
        Directory.CreateDirectory(backups);
        string name = $"{Path.GetFileName(savePath)}.{time.GetLocalNow().ToString(Stamp, CultureInfo.InvariantCulture)}";
        string file = Path.Combine(backups, name + ".bak");
        for (int n = 2; File.Exists(file); n++)
        {
            file = Path.Combine(backups, $"{name}-{n}.bak"); // a second copy within the same second must not replace the first
        }

        File.WriteAllBytes(file, original);
    }

    public IReadOnlyList<SaveBackup> List(string savePath)
    {
        string dir = FolderOf(savePath);
        string prefix = Path.GetFileName(savePath) + ".";
        return Directory.Exists(dir)
            ? [.. Directory.GetFiles(dir, $"{prefix}*.bak")
                .Select(f => new FileInfo(f))
                .Select(f => (File: f, Time: StampOf(f, prefix)))
                .OrderByDescending(f => f.Time).ThenByDescending(f => f.File.LastWriteTimeUtc) // copies of one second: the later written first
                .Select(f => new SaveBackup(f.File.FullName, f.Time, f.File.Length))]
            : [];
    }

    /// <summary>The time in the file name (its first 15 characters after the save's name; a "-2" may follow); the file's own when the name is not one the editor wrote.</summary>
    private static DateTime StampOf(FileInfo file, string prefix)
    {
        string text = file.Name[prefix.Length..^".bak".Length];
        return text.Length >= Stamp.Length && DateTime.TryParseExact(text[..Stamp.Length], Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t) ? t : file.LastWriteTime;
    }
}
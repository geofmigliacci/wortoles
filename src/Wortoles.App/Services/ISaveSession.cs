using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Services;

/// <summary>Reads and writes save files for the editor, so view models never touch the disk or the game process.</summary>
public interface ISaveSession
{
    /// <summary>The installed game's saves folder; null when Wartales is not found.</summary>
    string? SavesFolder { get; }

    /// <summary>The installed game, its version and store; null when Wartales is not found. The save does not store the game version, so this is the only one there is.</summary>
    InstalledGame? Game { get; }

    /// <summary>True while Wartales runs: it rewrites its save on exit, so nothing can be written then.</summary>
    bool IsGameRunning { get; }

    /// <summary>Uses <paramref name="dir"/> as the game's folder, also in later runs; false when it holds no Wartales install.</summary>
    bool UseGameFolder(string dir);

    /// <summary>The readable saves of the installed game, newest first; null when Wartales is not found.</summary>
    IReadOnlyList<SaveSummary>? ListSaves();

    /// <summary>Reads on a worker thread; touches no UI objects.</summary>
    Task<LoadedSave> OpenAsync(string path);

    /// <summary>
    /// Writes on a worker thread, so the document must not be edited until the task ends. False, with nothing written, while Wartales runs:
    /// the game rewrites its save on exit.
    /// </summary>
    Task<bool> SaveAsync(string path, SaveDocument doc);

    /// <summary>The copies the editor made of the save, newest first, each with its header and whether it equals the file now.</summary>
    IReadOnlyList<BackupEntry> ListBackups(string path);

    /// <summary>Puts a backup back as the save, on a worker thread. False, with nothing written, while Wartales runs.</summary>
    Task<bool> RestoreAsync(string path, SaveBackup backup);
}
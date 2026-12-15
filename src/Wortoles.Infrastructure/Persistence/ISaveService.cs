using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure.Persistence;

public interface ISaveService
{
    /// <summary>Loads the game data when needed; fails when the game is not installed, as the model is built from both.</summary>
    Task<SaveDocument> OpenAsync(string path);

    /// <summary>Builds, backs up, writes atomically, re-reads and verifies; restores the backup on failure.</summary>
    void Save(string path, SaveDocument doc);

    /// <summary>The copies made before the editor overwrote <paramref name="path"/>, newest first.</summary>
    IReadOnlyList<SaveBackup> Backups(string path);

    /// <summary>Puts a backup back in place of the save. The current file is backed up first, so a restore can itself be undone; a backup that does not verify is refused.</summary>
    void Restore(string path, SaveBackup from);
}
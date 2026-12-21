using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;

namespace Wortoles.App.Services;

public sealed class SaveSession(ISaveService service, ISaveLocator locator, IInstalledGameService installed, ISaveSummaryReader summaries, IGameProcessGuard guard, ISettingsService settings) : ISaveSession
{
    public string? SavesFolder => locator.FindGameDir() is { } dir ? SaveLocator.SavesDir(dir) : null;

    public InstalledGame? Game => installed.Find();

    public bool IsGameRunning => guard.IsGameRunning;

    public bool UseGameFolder(string dir)
    {
        if (!SaveLocator.IsGameDir(dir))
        {
            return false;
        }

        settings.Save(settings.Current with { GameFolder = dir });
        return true;
    }

    public IReadOnlyList<SaveSummary>? ListSaves() => locator.FindGameDir() is { } dir
        ? [.. locator.ListSaves(dir).Select(summaries.Read).OfType<SaveSummary>().OrderByDescending(x => x.SavedAt)]
        : null;

    public Task<LoadedSave> OpenAsync(string path) => Task.Run(async () => new LoadedSave(path, await service.OpenAsync(path), summaries.Read(path)));

    public IReadOnlyList<BackupEntry> ListBackups(string path)
    {
        byte[] open = File.ReadAllBytes(path);
        return [.. service.Backups(path).Select(b => new BackupEntry(b, summaries.Read(b.Path), b.Size == open.Length && File.ReadAllBytes(b.Path).AsSpan().SequenceEqual(open)))];
    }

    public Task<bool> RestoreAsync(string path, SaveBackup backup) => guard.IsGameRunning
        ? Task.FromResult(false)
        : Task.Run(() =>
        {
            service.Restore(path, backup);
            return true;
        });

    public Task<bool> SaveAsync(string path, SaveDocument doc) => guard.IsGameRunning
        ? Task.FromResult(false)
        : Task.Run(() =>
        {
            service.Save(path, doc);
            return true;
        });
}
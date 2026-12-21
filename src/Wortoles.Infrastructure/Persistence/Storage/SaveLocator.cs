using System.Security;

using Wortoles.Infrastructure.Settings;
using Wortoles.Infrastructure.Stores;

namespace Wortoles.Infrastructure.Persistence.Storage;

public sealed class SaveLocator : ISaveLocator
{
    private readonly ISettingsService settings;
    private readonly IReadOnlyList<IGameStore> stores;

    public SaveLocator(ISettingsService settings) : this(settings, new SteamStore(), new GogStore(), new EpicStore(), new XboxStore())
    {
    }

    /// <summary>Asks the given stores, in that order, instead of all those that sell the game.</summary>
    internal SaveLocator(ISettingsService settings, params IReadOnlyList<IGameStore> stores)
    {
        this.settings = settings;
        this.stores = stores;
    }

    /// <summary>True when <paramref name="dir"/> holds an install the editor can read: the game and its data.</summary>
    public static bool IsGameDir(string dir) =>
        File.Exists(Path.Combine(dir, "Wartales.exe")) && File.Exists(Path.Combine(dir, "res.pak"));

    /// <summary>Where the game installed in <paramref name="gameDir"/> keeps its saves.</summary>
    public static string SavesDir(string gameDir) => Path.Combine(gameDir, "save");

    public string? FindGameDir() => settings.Current.GameFolder is { } chosen && IsGameDir(chosen) ? chosen : Installs().FirstOrDefault()?.Folder;

    public GameInstall Install(string gameDir) => Installs().FirstOrDefault(i => SameFolder(i.Folder, gameDir)) ?? new(gameDir, GameStore.ChosenFolder, null);

    public IReadOnlyList<string> ListSaves(string gameDir)
    {
        string dir = SavesDir(gameDir);
        return Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.dat").Where(f => !Path.GetFileName(f).Equals("news.dat", StringComparison.OrdinalIgnoreCase)).Order().ToList()
            : [];
    }

    private static bool SameFolder(string a, string b) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)).Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

    /// <summary>A store whose records cannot be read counts as one without the game, so the next one is still asked.</summary>
    private static List<GameInstall> Installs(IGameStore store)
    {
        try
        {
            return [.. store.Find().Where(i => IsGameDir(i.Folder))];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return [];
        }
    }

    private IEnumerable<GameInstall> Installs() => stores.SelectMany(Installs);
}
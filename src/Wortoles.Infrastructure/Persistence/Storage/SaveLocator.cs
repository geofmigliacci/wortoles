using System.Text.RegularExpressions;

using Microsoft.Win32;

namespace Wortoles.Infrastructure.Persistence.Storage;

public sealed partial class SaveLocator : ISaveLocator
{
    private readonly Func<string?> steamPath;

    public SaveLocator() : this(RegistrySteamPath)
    {
    }

    /// <summary>Looks for the game under the given Steam folder instead of the one in the registry.</summary>
    internal SaveLocator(Func<string?> steamPath) => this.steamPath = steamPath;

    /// <summary>Where the game installed in <paramref name="gameDir"/> keeps its saves.</summary>
    public static string SavesDir(string gameDir) => Path.Combine(gameDir, "save");

    /// <summary>The Steam build id of the game installed in <paramref name="gameDir"/> (<c>buildid</c> in its <c>appmanifest</c>, two folders up); null when it cannot be read.</summary>
    public static string? BuildId(string gameDir)
    {
        string manifest = Path.GetFullPath(Path.Combine(gameDir, "..", "..", "appmanifest_1527950.acf"));
        try
        {
            return File.Exists(manifest) && BuildIdRegex().Match(File.ReadAllText(manifest)) is { Success: true } m ? m.Groups[1].Value : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    public string? FindGameDir()
    {
        string? steam = steamPath();
        if (steam is null)
        {
            return null;
        }

        List<string> libs = new List<string> { steam };
        string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            libs.AddRange(PathRegex().Matches(File.ReadAllText(vdf)).Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
        }

        return libs.Select(l => Path.Combine(l, "steamapps", "common", "Wartales"))
            .FirstOrDefault(d => File.Exists(Path.Combine(d, "Wartales.exe")));
    }

    public IReadOnlyList<string> ListSaves(string gameDir)
    {
        string dir = SavesDir(gameDir);
        return Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.dat").Where(f => !Path.GetFileName(f).Equals("news.dat", StringComparison.OrdinalIgnoreCase)).Order().ToList()
            : [];
    }

    private static string? RegistrySteamPath() =>
        OperatingSystem.IsWindows()
            ? (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)?.Replace('/', '\\')
            : null;

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex PathRegex();

    [GeneratedRegex("\"buildid\"\\s+\"(\\d+)\"")]
    private static partial Regex BuildIdRegex();
}
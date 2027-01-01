using System.Text.RegularExpressions;

using Microsoft.Win32;

namespace Wortoles.Infrastructure.Install;

/// <summary>Steam: <c>libraryfolders.vdf</c> lists the libraries, and the <c>appmanifest</c> of the game in its library holds the build id.</summary>
internal sealed partial class SteamStore(Func<string?> steamPath) : IGameStore
{
    public SteamStore() : this(RegistryPath)
    {
    }

    public IEnumerable<GameInstall> Find()
    {
        if (steamPath() is not { } steam)
        {
            return [];
        }

        List<string> libraries = [steam];
        string vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
        {
            libraries.AddRange(PathRegex().Matches(File.ReadAllText(vdf)).Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
        }

        return libraries.Select(l => Path.Combine(l, "steamapps")).Select(apps => new GameInstall(Path.Combine(apps, "common", "Wartales"), GameStore.Steam, BuildId(apps)));
    }

    private static string? BuildId(string apps)
    {
        string manifest = Path.Combine(apps, "appmanifest_1527950.acf");
        try
        {
            return File.Exists(manifest) && BuildIdRegex().Match(File.ReadAllText(manifest)) is { Success: true } m ? m.Groups[1].Value : null;
        }
        catch (IOException)
        {
            return null;
        }
    }

    private static string? RegistryPath() =>
        OperatingSystem.IsWindows()
            ? (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string)?.Replace('/', '\\')
            : null;

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex PathRegex();

    [GeneratedRegex("\"buildid\"\\s+\"(\\d+)\"")]
    private static partial Regex BuildIdRegex();
}
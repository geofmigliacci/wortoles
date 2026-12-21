using System.Reflection;
using System.Runtime.InteropServices;

using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Stores;

namespace Wortoles.App.Services;

/// <summary>What the editor knows about itself, for the footer and the diagnostics.</summary>
public static class AppInfo
{
    /// <summary>The version of the app ("0.1.0"), without the commit the SDK appends.</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";

    /// <summary>The footer: "Wartales 1.0.49997 · build 27409922 (Steam) · Wortoles 0.1.0", without what is not known.</summary>
    public static string About(InstalledGame? game) => game is null ? $"Wortoles {Version}" : $"{GameLabel(game)} · Wortoles {Version}";

    /// <summary>The installed game on one line, its own version first: "Wartales 1.0.49997 · build 27409922 (Steam)".</summary>
    public static string GameLabel(InstalledGame game)
    {
        string? store = game.StoreVersion is { } number ? $"{NumberName(game.Store)} {number}" : null;
        string versions = string.Join(" · ", new[] { game.Version, store }.OfType<string>());
        return versions.Length > 0 ? $"Wartales {versions} ({StoreName(game.Store)})" : $"Wartales ({StoreName(game.Store)})";
    }

    /// <summary>The versions a bug report needs: no save name or path.</summary>
    public static string Diagnostics(InstalledGame? game)
    {
        List<string> lines = [$"Wortoles {Version}"];
        if (game is null)
        {
            lines.Add("Wartales not found");
        }
        else
        {
            lines.Add($"Wartales {game.Version ?? "version unknown"}");
            lines.Add($"Store: {StoreName(game.Store)}");
            if (game.Store != GameStore.ChosenFolder)
            {
                lines.Add($"{StoreName(game.Store)} {NumberName(game.Store)}: {game.StoreVersion ?? "unknown"} (differs in other stores)");
            }
        }

        lines.Add(RuntimeInformation.OSDescription);
        lines.Add($".NET {Environment.Version}");
        return string.Join('\n', lines);
    }

    private static string StoreName(GameStore store) => store switch
    {
        GameStore.Gog => "GOG",
        GameStore.ChosenFolder => "Chosen folder",
        _ => store.ToString(),
    };

    /// <summary>What the store's own number is: a build at Steam and GOG, a version at Epic, the package's version at Xbox.</summary>
    private static string NumberName(GameStore store) => store switch
    {
        GameStore.Epic => "version",
        GameStore.Xbox => "package",
        _ => "build",
    };
}
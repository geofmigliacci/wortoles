using Microsoft.Win32;

namespace Wortoles.Infrastructure.Install;

/// <summary>GOG, with or without Galaxy: a registry key per game, named after its product id.</summary>
internal sealed class GogStore(Func<string, string?> value) : IGameStore
{
    public GogStore() : this(RegistryValue)
    {
    }

    public IEnumerable<GameInstall> Find() => value("path") is { } path ? [new GameInstall(path, GameStore.Gog, value("buildId"))] : [];

    private static string? RegistryValue(string name) =>
        OperatingSystem.IsWindows()
            ? Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\GOG.com\Games\1272361289", name, null) as string
            : null;
}
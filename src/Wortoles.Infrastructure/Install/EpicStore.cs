using System.Text.Json;

namespace Wortoles.Infrastructure.Install;

/// <summary>Epic Games: a JSON <c>.item</c> file per installed game or DLC, all in one folder.</summary>
internal sealed class EpicStore(string manifests) : IGameStore
{
    public EpicStore() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests"))
    {
    }

    public IEnumerable<GameInstall> Find() => Directory.Exists(manifests) ? Directory.GetFiles(manifests, "*.item").Select(Read).OfType<GameInstall>() : [];

    /// <summary>Null for a DLC, which has the folder of its game but its own version, and for a file that cannot be read.</summary>
    private static GameInstall? Read(string file)
    {
        try
        {
            Item? item = JsonSerializer.Deserialize<Item>(File.ReadAllText(file));
            return item is { InstallLocation: { Length: > 0 } folder } && (item.MainGameCatalogItemId ?? item.CatalogItemId) == item.CatalogItemId
                ? new(folder, GameStore.Epic, item.AppVersionString)
                : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    private sealed record Item(string? InstallLocation, string? AppVersionString, string? CatalogItemId, string? MainGameCatalogItemId);
}
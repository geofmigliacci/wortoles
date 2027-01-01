using Wortoles.Domain;
using Wortoles.Infrastructure.GameData.Texts;
using Wortoles.Infrastructure.Install;
using Wortoles.Infrastructure.Pak;

namespace Wortoles.Infrastructure.GameData;

public sealed class GameDataService(ISaveLocator locator, IGameTextsReader textsReader, IGameCatalogReader catalogReader) : IGameData
{
    private readonly Lock gate = new();
    private PakArchive? res;
    private PakArchive? assets;
    private Task<GameCatalog?>? load;

    /// <summary>Read once; a load that found no game is tried again, since the user can choose the game's folder meanwhile.</summary>
    public Task<GameCatalog?> LoadAsync()
    {
        if (load is { IsCompletedSuccessfully: true, Result: null })
        {
            load = null;
        }

        return load ??= Task.Run(Load);
    }

    public byte[]? ReadAtlas(string file)
    {
        PakArchive? assetsPak;
        PakArchive? resPak;
        lock (gate)
        {
            assetsPak = assets;
            resPak = res;
        }

        // Outside the lock: each read opens the file for itself, so pictures can be read at the same time.
        if (assetsPak?.Contains(file) == true)
        {
            return assetsPak.Read(file);
        }

        return resPak?.Contains(file) == true ? resPak.Read(file) : null;
    }

    private GameCatalog? Load()
    {
        string? dir = locator.FindGameDir();
        string resPath = dir is null ? string.Empty : Path.Combine(dir, "res.pak");
        if (!File.Exists(resPath))
        {
            return null;
        }

        PakArchive resPak = new(resPath);
        string assetsPath = Path.Combine(dir!, "assets.pak");
        PakArchive? assetsPak = File.Exists(assetsPath) ? new PakArchive(assetsPath) : null;
        GameCatalog catalog = catalogReader.Read(resPak.Read("data.cdb"), textsReader.Read(resPak, dir!, "en"));
        lock (gate)
        {
            res = resPak;
            assets = assetsPak;
        }

        return catalog;
    }
}
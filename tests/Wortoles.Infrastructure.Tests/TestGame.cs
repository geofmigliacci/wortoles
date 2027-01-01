using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.GameData.Texts;
using Wortoles.Infrastructure.Install;

namespace Wortoles.Infrastructure.Tests;

/// <summary>
/// The game data the tests read: the committed copy of the game's <c>data.cdb</c> and English texts (<c>tests/Fixtures/game</c>, refreshed with
/// <c>dotnet run --project tools/Wortoles.Tools -- extract-game-data</c>) wrapped in a throw-away <c>res.pak</c>, so no install is needed.
/// </summary>
internal static class TestGame
{
    /// <summary>Loaded on a pool thread, so blocking on it cannot deadlock xUnit's synchronization context.</summary>
    private static readonly Lazy<(GameDataService Files, GameCatalog Catalog)> Loaded = new(() => Task.Run(Load).GetAwaiter().GetResult());

    /// <summary>The loader that read <see cref="Data"/>.</summary>
    public static IGameData Files => Loaded.Value.Files;

    public static GameCatalog Data => Loaded.Value.Catalog;

    public static Task<GameCatalog> LoadAsync() => Task.FromResult(Data);

    /// <summary>A loader for the game that <paramref name="locator"/> finds.</summary>
    public static GameDataService Loader(ISaveLocator locator) => new(locator, new GameTextsReader(), new GameCatalogReader(new GameTranslator()));

    /// <summary>A game whose files give <paramref name="catalog"/>.</summary>
    public static IGameData With(GameCatalog catalog)
    {
        IGameData game = Substitute.For<IGameData>();
        game.LoadAsync().Returns(catalog);
        return game;
    }

    private static async Task<(GameDataService, GameCatalog)> Load()
    {
        string dir = Directory.CreateTempSubdirectory("wortoles-game-").FullName;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(dir, true);
        string game = Path.Combine(AppContext.BaseDirectory, "Fixtures", "game");
        TestPak.Write(
            Path.Combine(dir, "res.pak"),
            ("data.cdb", await File.ReadAllBytesAsync(Path.Combine(game, "data.cdb"))),
            ("lang/export_en.xml", await File.ReadAllBytesAsync(Path.Combine(game, "export_en.xml"))));
        GameDataService data = Loader(new Locator(dir));
        GameCatalog catalog = (await data.LoadAsync())!;
        catalog.Should().NotBeNull();
        return (data, catalog);
    }

    private sealed class Locator(string dir) : ISaveLocator
    {
        public string? FindGameDir() => dir;

        public GameInstall Install(string gameDir) => new(gameDir, GameStore.ChosenFolder, null);

        public IReadOnlyList<string> ListSaves(string gameDir) => [];
    }
}
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;
using Wortoles.Infrastructure.Stores;

namespace Wortoles.Infrastructure.Tests.Persistence;

public sealed class SaveLocatorTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("wortoles-locator-").FullName;

    public void Dispose()
    {
        Directory.Delete(root, true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void ListSaves_ReturnsTheDatFilesSorted_WithoutTheNewsFile()
    {
        string game = Path.Combine(root, "game");
        string saves = Directory.CreateDirectory(Path.Combine(game, "save")).FullName;
        foreach (string file in new[] { "b.dat", "a.dat", "News.dat", "notes.txt" })
        {
            File.WriteAllText(Path.Combine(saves, file), string.Empty);
        }

        Locator(null).ListSaves(game).Select(Path.GetFileName).Should().Equal("a.dat", "b.dat");
        Locator(null).ListSaves(Path.Combine(root, "nowhere")).Should().BeEmpty();
    }

    [Fact]
    public void FindGameDir_IsTheFirstInstallThatHoldsTheGame_AndSkipsAStoreThatFails()
    {
        FakeStore failing = new(() => throw new UnauthorizedAccessException());
        string first = Game("first");
        string noData = Game("no data");
        File.Delete(Path.Combine(noData, "res.pak"));

        Locator(null, failing, Store(Path.Combine(root, "uninstalled"), noData), Store(first), Store(Game("second"))).FindGameDir().Should().Be(first);
        Locator(null, failing, Store(noData), Store()).FindGameDir().Should().BeNull();
    }

    [Fact]
    public void FindGameDir_PrefersTheChosenFolder_WhileItHoldsTheGame()
    {
        string installed = Game("installed");
        string chosen = Game("chosen");
        SaveLocator locator = Locator(chosen, Store(installed));
        locator.FindGameDir().Should().Be(chosen);
        Locator(chosen).FindGameDir().Should().Be(chosen, "it needs no store");

        File.Delete(Path.Combine(chosen, "res.pak"));
        locator.FindGameDir().Should().Be(installed);
    }

    [Fact]
    public void Install_IsTheStoreAndVersionOfThatFolder_OrAChosenFolder()
    {
        string first = Game("first");
        string second = Game("second");
        string other = Game("other");
        SaveLocator locator = Locator(null, Store(first), Store(second));

        locator.Install(first).Should().Be(new GameInstall(first, GameStore.Steam, "version of first"));
        locator.Install(second.ToUpperInvariant() + Path.DirectorySeparatorChar).Version.Should().Be("version of second");
        locator.Install(other).Should().Be(new GameInstall(other, GameStore.ChosenFolder, null));
    }

    private static SaveLocator Locator(string? chosen, params IReadOnlyList<IGameStore> stores)
    {
        ISettingsService settings = Substitute.For<ISettingsService>();
        settings.Current.Returns(new UserSettings { GameFolder = chosen });
        return new(settings, stores);
    }

    private static FakeStore Store(params string[] folders) => new(() => folders.Select(f => new GameInstall(f, GameStore.Steam, "version of " + Path.GetFileName(f))));

    private string Game(string name)
    {
        string game = Directory.CreateDirectory(Path.Combine(root, name)).FullName;
        File.WriteAllText(Path.Combine(game, "Wartales.exe"), string.Empty);
        File.WriteAllText(Path.Combine(game, "res.pak"), string.Empty);
        return game;
    }

    /// <summary>By hand: NSubstitute cannot see an internal interface.</summary>
    private sealed class FakeStore(Func<IEnumerable<GameInstall>> find) : IGameStore
    {
        public IEnumerable<GameInstall> Find() => find();
    }
}
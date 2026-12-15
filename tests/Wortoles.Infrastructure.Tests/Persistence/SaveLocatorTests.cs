using Wortoles.Infrastructure.Persistence.Storage;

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

        new SaveLocator().ListSaves(game).Select(Path.GetFileName).Should().Equal("a.dat", "b.dat");
        new SaveLocator().ListSaves(Path.Combine(root, "nowhere")).Should().BeEmpty();
    }

    [Fact]
    public void FindGameDir_LooksInTheSteamFolder_ThenInTheOtherLibraries()
    {
        string steam = Library("steam", withGame: false);
        string second = Library("second", withGame: true);
        File.WriteAllText(
            Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
            $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{second.Replace("\\", "\\\\")}\"\n\t}}\n}}");

        new SaveLocator(() => steam).FindGameDir().Should().Be(Path.Combine(second, "steamapps", "common", "Wartales"));

        string here = Library("here", withGame: true);
        new SaveLocator(() => here).FindGameDir().Should().Be(Path.Combine(here, "steamapps", "common", "Wartales"));
    }

    [Fact]
    public void FindGameDir_IsNull_WithoutSteamOrWithoutTheGame()
    {
        new SaveLocator(() => null).FindGameDir().Should().BeNull();
        new SaveLocator(() => Library("empty", withGame: false)).FindGameDir().Should().BeNull();
    }

    [Fact]
    public void BuildId_IsReadFromTheAppManifest_NextToTheCommonFolder()
    {
        string lib = Library("build", withGame: true);
        string game = Path.Combine(lib, "steamapps", "common", "Wartales");
        File.WriteAllText(Path.Combine(lib, "steamapps", "appmanifest_1527950.acf"), "\"AppState\"\n{\n\t\"appid\"\t\t\"1527950\"\n\t\"buildid\"\t\t\"27230233\"\n}");

        SaveLocator.BuildId(game).Should().Be("27230233");
    }

    [Fact]
    public void BuildId_IsNull_WithoutAManifestOrABuildId()
    {
        string lib = Library("nobuild", withGame: true);
        string game = Path.Combine(lib, "steamapps", "common", "Wartales");
        SaveLocator.BuildId(game).Should().BeNull();

        File.WriteAllText(Path.Combine(lib, "steamapps", "appmanifest_1527950.acf"), "\"AppState\"\n{\n}");
        SaveLocator.BuildId(game).Should().BeNull();
    }

    private string Library(string name, bool withGame)
    {
        string lib = Path.Combine(root, name);
        string game = Path.Combine(lib, "steamapps", "common", "Wartales");
        Directory.CreateDirectory(game);
        if (withGame)
        {
            File.WriteAllText(Path.Combine(game, "Wartales.exe"), string.Empty);
        }

        return lib;
    }
}
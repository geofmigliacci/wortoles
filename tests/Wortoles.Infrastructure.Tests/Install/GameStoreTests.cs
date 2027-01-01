using System.Text;

using Wortoles.Infrastructure.Install;

namespace Wortoles.Infrastructure.Tests.Install;

/// <summary>Each store, over records laid out the way that store writes them.</summary>
public sealed class GameStoreTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("wortoles-stores-").FullName;

    public void Dispose()
    {
        Directory.Delete(root, true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Steam_LooksInEveryLibrary_AndReadsTheBuildIdOfTheAppManifest()
    {
        string second = Path.Combine(root, "second");
        Write("steam/steamapps/libraryfolders.vdf", $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{second.Replace("\\", "\\\\")}\"\n\t}}\n}}");
        Write("steam/steamapps/appmanifest_1527950.acf", "\"AppState\"\n{\n}");
        Write("second/steamapps/appmanifest_1527950.acf", "\"AppState\"\n{\n\t\"appid\"\t\t\"1527950\"\n\t\"buildid\"\t\t\"27230233\"\n}");
        string steam = Path.Combine(root, "steam");

        new SteamStore(() => steam).Find().Should().Equal(
            new GameInstall(Path.Combine(steam, "steamapps", "common", "Wartales"), GameStore.Steam, null),
            new GameInstall(Path.Combine(second, "steamapps", "common", "Wartales"), GameStore.Steam, "27230233"));
        new SteamStore(() => null).Find().Should().BeEmpty();
    }

    [Fact]
    public void Gog_ReadsTheFolderAndTheBuildIdOfTheRegistry()
    {
        Dictionary<string, string> key = new() { ["path"] = @"D:\GOG Games\Wartales", ["buildId"] = "60288291295685145" };

        new GogStore(key.GetValueOrDefault).Find().Should().Equal(new GameInstall(@"D:\GOG Games\Wartales", GameStore.Gog, "60288291295685145"));
        new GogStore(_ => null).Find().Should().BeEmpty();
    }

    [Fact]
    public void Epic_ReadsTheGames_WithoutTheirDlcNorABrokenFile()
    {
        Write("manifests/a.item", """{ "DisplayName": "A DLC", "InstallLocation": "D:\\Epic\\Wartales", "AppVersionString": "dlc", "CatalogItemId": "2", "MainGameCatalogItemId": "1" }""");
        Write("manifests/b.item", """{ "FormatVersion": 0, "InstallLocation": "D:\\Epic\\Wartales", "AppVersionString": "1.0.49836", "CatalogItemId": "1", "MainGameCatalogItemId": "1" }""");
        Write("manifests/c.item", "{ \"InstallLocation\": ");
        Write("manifests/d.item", "{}");

        new EpicStore(Path.Combine(root, "manifests")).Find().Should().Equal(new GameInstall(@"D:\Epic\Wartales", GameStore.Epic, "1.0.49836"));
        new EpicStore(Path.Combine(root, "nowhere")).Find().Should().BeEmpty();
    }

    [Fact]
    public void Xbox_LooksInTheFoldersOfTheGamingRoot_AndReadsTheVersionOfTheAppManifest()
    {
        string drive = Directory.CreateDirectory(Path.Combine(root, "drive")).FullName;
        File.WriteAllBytes(Path.Combine(drive, ".GamingRoot"), [.. "RGBX"u8, 2, 0, 0, 0, .. Encoding.Unicode.GetBytes("XboxGames\0Gone\0")]);
        Write("drive/XboxGames/Broken/Content/appxmanifest.xml", "<Package");
        Write("drive/XboxGames/Wartales/Content/appxmanifest.xml", """<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"><Identity Name="7286ShiroGamesSAS.Wartales" Version="1.0.4.0" /></Package>""");
        string other = Directory.CreateDirectory(Path.Combine(root, "other")).FullName;
        File.WriteAllText(Path.Combine(other, ".GamingRoot"), "something else");

        new XboxStore(() => [other, drive, root]).Find().Should().BeEquivalentTo(
        [
            new GameInstall(Path.Combine(drive, "XboxGames", "Broken", "Content"), GameStore.Xbox, null),
            new GameInstall(Path.Combine(drive, "XboxGames", "Wartales", "Content"), GameStore.Xbox, "1.0.4.0"),
        ]);
    }

    private void Write(string path, string content)
    {
        string file = Path.Combine(root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
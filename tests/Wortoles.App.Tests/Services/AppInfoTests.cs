using Wortoles.App.Services;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Stores;

namespace Wortoles.App.Tests.Services;

public class AppInfoTests
{
    [Theory]
    [InlineData("1.0.49997", GameStore.Steam, "27409922", "Wartales 1.0.49997 · build 27409922 (Steam)")]
    [InlineData(null, GameStore.Steam, "27409922", "Wartales build 27409922 (Steam)")]
    [InlineData("1.0.49997", GameStore.Gog, "60288291295685145", "Wartales 1.0.49997 · build 60288291295685145 (GOG)")]
    [InlineData("1.0.49997", GameStore.Epic, "1.0.49997", "Wartales 1.0.49997 · version 1.0.49997 (Epic)")]
    [InlineData(null, GameStore.Xbox, "1.0.4.0", "Wartales package 1.0.4.0 (Xbox)")]
    [InlineData("1.0.49997", GameStore.ChosenFolder, null, "Wartales 1.0.49997 (Chosen folder)")]
    [InlineData(null, GameStore.ChosenFolder, null, "Wartales (Chosen folder)")]
    public void About_PutsTheGamesOwnVersionFirst_ThenTheStoresNumber(string? version, GameStore store, string? storeVersion, string expected) =>
        AppInfo.About(new InstalledGame(version, store, storeVersion)).Should().Be($"{expected} · Wortoles {AppInfo.Version}");

    [Fact]
    public void Diagnostics_NameTheStore_AndSayItsNumberIsItsOwn()
    {
        Game(new("1.0.49997", GameStore.Steam, "27409922")).Should().Equal("Wartales 1.0.49997", "Store: Steam", "Steam build: 27409922 (differs in other stores)");
        Game(new(null, GameStore.Xbox, null)).Should().Equal("Wartales version unknown", "Store: Xbox", "Xbox package: unknown (differs in other stores)");
        Game(new("1.0.49997", GameStore.ChosenFolder, null)).Should().Equal("Wartales 1.0.49997", "Store: Chosen folder");
        Game(null).Should().Equal("Wartales not found");
    }

    /// <summary>The lines about the game: without the app's first one, and the system's last two.</summary>
    private static string[] Game(InstalledGame? game) => AppInfo.Diagnostics(game).Split('\n')[1..^2];
}
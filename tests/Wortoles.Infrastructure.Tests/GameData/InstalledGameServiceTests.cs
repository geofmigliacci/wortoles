using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Stores;

namespace Wortoles.Infrastructure.Tests.GameData;

public class InstalledGameServiceTests
{
    private readonly ISaveLocator locator = Substitute.For<ISaveLocator>();
    private readonly IGameVersionReader versions = Substitute.For<IGameVersionReader>();

    [Fact]
    public void Find_JoinsTheGamesVersionAndItsStore()
    {
        locator.FindGameDir().Returns("game");
        locator.Install("game").Returns(new GameInstall("game", GameStore.Gog, "60288"));
        versions.Read("game").Returns("1.0.49997");

        new InstalledGameService(locator, versions).Find().Should().Be(new InstalledGame("1.0.49997", GameStore.Gog, "60288"));
    }

    [Fact]
    public void Find_WithoutTheGame_IsNull()
    {
        locator.FindGameDir().Returns((string?)null);

        new InstalledGameService(locator, versions).Find().Should().BeNull();
    }
}
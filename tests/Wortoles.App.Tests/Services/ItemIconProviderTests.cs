using Avalonia;
using Avalonia.Media;

using Microsoft.Extensions.Logging.Abstractions;

using Wortoles.App.Services;
using Wortoles.App.Tests.Pages.Party;
using Wortoles.Domain.Units;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Services;

[Collection(nameof(PartyViewTests))] // pictures need its Avalonia
public class ItemIconProviderTests
{
    private static readonly Look Bald = new(false, 0, Look.Bald, Look.Shaven, 0, 0, unchecked((int)0xffcea9a3), 0, 0, 0);

    [Fact]
    public async Task Portraits_AreLargeOnThePage_AndSmallInTheList()
    {
        await PartyViewTests.Session.Dispatch(async () =>
        {
            IGameData game = Substitute.For<IGameData>();
            game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
            game.ReadAtlas("chars/Basemesh/ModelFace1.fbx").Returns(FakeModel.Triangle("Mat_BasemeshFace1_M", "skin.png"));
            game.ReadAtlas("skin.png").Returns(FakeTexture.Plain(FakeTexture.White));
            using ItemIconProvider icons = new(game, NullLogger<ItemIconProvider>.Instance);

            (await icons.DrawPortraitAsync(Bald, 0))!.Size.Should().Be(new Size(640, 640));
            (await icons.DrawHeadAsync(Bald))!.Size.Should().Be(new Size(120, 120));
            return true;
        }, CancellationToken.None);
    }

    [Fact]
    public async Task Portraits_AreLeftOut_WithoutTheGame_OrWithFilesOfAnotherVersion()
    {
        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        using ItemIconProvider icons = new(game, NullLogger<ItemIconProvider>.Instance);
        await NothingShows();

        game.ReadAtlas(Arg.Any<string>()).Returns("HMD\u0007 another version"u8.ToArray());
        await NothingShows();

        byte[] cut = FakeModel.Triangle("Mat_BasemeshFace1_M", "skin.png")[..^20];
        game.ReadAtlas(Arg.Any<string>()).Returns(cut);
        await NothingShows();

        async Task NothingShows()
        {
            IImage?[] shown = [await icons.DrawPortraitAsync(Bald, 0), await icons.DrawHeadAsync(Bald)];
            shown.Should().OnlyContain(i => i == null);
        }
    }
}
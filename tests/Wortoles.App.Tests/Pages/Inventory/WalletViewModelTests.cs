using Avalonia.Media;

using Wortoles.App.Pages.Inventory;
using Wortoles.App.Services;
using Wortoles.Domain.Wallet;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Inventory;

public class WalletViewModelTests
{
    [Fact]
    public async Task Wallet_ShowsEveryCounterByItsGameName_AndHappinessAndValourAreSaved()
    {
        WalletViewModel wallet = new(Substitute.For<IItemIconProvider>());

        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);

        await wallet.LoadAsync(doc.Campaign, doc.Catalog);

        wallet.Resources.Select(r => r.Name).Should().Contain(["Krowns", "Happiness", "Valour Point"]);
        doc.HasChanges.Should().BeFalse();
        wallet.Resources.Single(r => r.Kind == "Happiness").Count = 20;
        wallet.Resources.Single(r => r.Kind == "ActionPoint").Count = 11;
        PartyWallet back = Fixtures.Load(doc.Build()).Campaign.Wallet;

        (back.Find("Happiness")!.Count, back.Find("ActionPoint")!.Count).Should().Be((20, 11));
        back.Find("Gold")!.Count.Should().Be(doc.Campaign.Wallet.Find("Gold")!.Count);
    }

    [Fact]
    public async Task EachCounter_ShowsTheGamesPictureOfIt()
    {
        IItemIconProvider icons = Substitute.For<IItemIconProvider>();
        IImage gold = Substitute.For<IImage>();
        icons.GetIcon(Arg.Is<Wortoles.Domain.GameData.Item>(i => i.Kind == "Gold")).Returns(gold);
        WalletViewModel wallet = new(icons);
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);

        await wallet.LoadAsync(doc.Campaign, doc.Catalog);
        wallet.Resources.Single(r => r.Kind == "Gold").Icon.Should().BeSameAs(gold);

        await wallet.LoadAsync(doc.Campaign, null);
        wallet.Resources.Should().OnlyContain(r => r.Icon == null, "without the game data there is no picture");
    }

    [Fact]
    public async Task ACounterTheSaveLacks_SetBackToZero_IsTakenBack_AndTheSaveHasNoChange()
    {
        WalletViewModel wallet = new(Substitute.For<IItemIconProvider>());
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        await wallet.LoadAsync(doc.Campaign, doc.Catalog);
        ResourceRow knowledge = wallet.Resources.Single(r => r.Kind == "Knowledge");
        knowledge.IsNew.Should().BeTrue("this save has no Knowledge entry");

        knowledge.Count = 10;
        doc.Campaign.Wallet.Find("Knowledge").Should().NotBeNull();
        doc.HasChanges.Should().BeTrue();
        knowledge.Count = 0;

        doc.Campaign.Wallet.Find("Knowledge").Should().BeNull();
        knowledge.IsNew.Should().BeTrue();
        doc.HasChanges.Should().BeFalse();
    }
}
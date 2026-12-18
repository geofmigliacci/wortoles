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
    public async Task Wallet_HidesTheCountersTheEditorDoesNotOffer()
    {
        WalletViewModel wallet = new(Substitute.For<IItemIconProvider>());

        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);

        await wallet.LoadAsync(doc.Campaign, doc.Catalog);

        wallet.Resources.Select(r => r.Kind).Should().Contain("Gold").And.NotContain(WalletRules.Hidden);
        doc.HasChanges.Should().BeFalse();
        wallet.Resources.First(r => r.Kind == "Gold").Count += 1;
        doc.HasChanges.Should().BeTrue();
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
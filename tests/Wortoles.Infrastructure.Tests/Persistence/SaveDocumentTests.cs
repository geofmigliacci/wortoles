using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Domain.Wallet;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Persistence;

public class SaveDocumentTests
{
    [Fact]
    public void AddResource_GivesTheWalletAnEntryItLacked_AndKeepsEverythingElse()
    {
        SaveDocument d = Fixtures.Open(Fixtures.ThreePlayers);
        PartyWallet wallet = d.Campaign.Wallet;
        wallet.Find("Knowledge").Should().BeNull("the fixtures are saves that never earned Knowledge");
        wallet.CanAdd.Should().BeTrue();

        wallet.Add("Knowledge", 5);
        wallet.Add("Knowledge", 7); // asking again replaces the amount
        wallet.Find("Gold")!.Count = 4242;
        SaveDocument back = Fixtures.RoundTrip(d);

        PartyWallet after = back.Campaign.Wallet;
        after.Find("Knowledge")!.Count.Should().Be(7);
        after.Find("Gold")!.Count.Should().Be(4242);
        after.Resources.Select(r => r.Kind).Should().Equal(wallet.Resources.Select(r => r.Kind));
        Fixtures.Walk(back.File).Objects.Count.Should().Be(Fixtures.Walk(d.File).Objects.Count + 1);
        back.Campaign.Units.Select(u => u.Uid).Should().Equal(d.Campaign.Units.Select(u => u.Uid));
        after.CanAdd.Should().BeTrue();

        after.Find("Knowledge")!.Count = 9;
        Fixtures.RoundTrip(back).Campaign.Wallet.Find("Knowledge")!.Count.Should().Be(9);
    }

    [Fact]
    public void AddResource_RefusesWhatTheWalletAlreadyHasOrTheEditorDoesNotOffer()
    {
        PartyWallet wallet = Fixtures.Open(Fixtures.ThreePlayers).Campaign.Wallet;

        wallet.Invoking(w => w.Add("Gold", 5)).Should().Throw<InvalidOperationException>();
        wallet.Invoking(w => w.Add("ActionPoint", 5)).Should().Throw<ArgumentException>();
        wallet.Invoking(w => w.Add("Knowledge", 0)).Should().Throw<ArgumentOutOfRangeException>();
    }

    /// <summary>Both are new objects: each needs its own uid.</summary>
    [Fact]
    public void AResource_RefusesAnAmountTheGameCannotHold()
    {
        Resource gold = Fixtures.Open(Fixtures.ThreePlayers).Campaign.Wallet.Find("Gold")!;

        gold.Invoking(g => g.Count = -1).Should().Throw<ArgumentOutOfRangeException>();
        gold.Invoking(g => g.Count = WalletRules.MaxCount + 1).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void NewTraitAndNewResource_CanBeSavedTogether()
    {
        SaveDocument d = Fixtures.Open(Fixtures.ThreePlayers);
        Unit unit = d.Campaign.Units.First(u => u.InParty && u.Traits.All(t => t.Kind != "Strong"));

        unit.AddTrait("Strong");
        d.Campaign.Wallet.Add("Knowledge", 1);
        Campaign back = Fixtures.RoundTrip(d).Campaign;

        back.Units.First(u => u.Uid == unit.Uid).Traits.Select(t => t.Kind).Should().Contain("Strong");
        back.Wallet.Find("Knowledge")!.Count.Should().Be(1);
    }

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void NoEdits_BodyUnchanged(string fixture)
    {
        SaveDocument d = Fixtures.Open(fixture);

        d.HasChanges.Should().BeFalse();
        d.Build().Body.Should().Equal(d.File.Body);
    }

    [Fact]
    public void Registry_ListsEveryCommittedSave()
    {
        string dir = Path.GetDirectoryName(Fixtures.Path(Fixtures.ThreePlayers))!;
        Directory.GetFiles(dir, "*.dat").Select(Path.GetFileName).Should().BeEquivalentTo(((IEnumerable<object[]>)Fixtures.All).Select(row => (string)row[0]));
    }
}
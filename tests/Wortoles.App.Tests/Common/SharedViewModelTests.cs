using Wortoles.App.Common;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;

namespace Wortoles.App.Tests.Common;

/// <summary>The two bases the pages share: the search picker and the one-player-at-a-time page.</summary>
public class SharedViewModelTests
{
    [Fact]
    public void Picker_FiltersBySearch_AndSelectionTurnsHasSelectionOn()
    {
        AddTraitViewModel dialog = new([Trait("Sickly"), Trait("Brave")]);
        List<string> changed = [];
        dialog.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        dialog.Results.Should().HaveCount(2);
        dialog.HasSelection.Should().BeFalse();

        dialog.Search = "  bRAV "; // trimmed, whatever the capitals
        dialog.Results.Select(t => t.Id).Should().Equal("Brave");
        changed.Should().Contain(nameof(AddTraitViewModel.Results));

        dialog.Selected = dialog.Results.First();
        dialog.HasSelection.Should().BeTrue();
        changed.Should().Contain(nameof(AddTraitViewModel.HasSelection));
    }

    [Fact]
    public void Picker_SaysWhenTheSearchFindsNothing_AndClearsIt()
    {
        AddTraitViewModel dialog = new([Trait("Sickly"), Trait("Brave")]);
        dialog.Notice.Should().BeNull();
        dialog.AsksToSelect.Should().BeTrue();
        List<string> changed = [];
        dialog.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        dialog.Search = " zzz ";

        dialog.Notice!.Title.Should().Be("No result for \"zzz\"");
        dialog.Notice.Message.Should().Be("Try another name.");
        dialog.AsksToSelect.Should().BeFalse("there is nothing to select");
        changed.Should().Contain([nameof(AddTraitViewModel.Notice), nameof(AddTraitViewModel.AsksToSelect)]);

        dialog.Notice.Command!.Execute(null);
        dialog.Search.Should().BeEmpty();
        dialog.Notice.Should().BeNull();

        dialog.Selected = dialog.Results.First();
        dialog.AsksToSelect.Should().BeFalse();
    }

    [Fact]
    public void Picker_WithNothingToOffer_AndNoSearch_HasNoNotice()
    {
        AddTraitViewModel dialog = new([]) { Search = "  " };

        dialog.Notice.Should().BeNull();
    }

    [Fact]
    public void Pickers_DescribeTheSelection()
    {
        Trait brave = new("Brave", "Brave", "Brave: +::bonus:: morale", 3, true, [], new Dictionary<string, double> { ["bonus"] = 9 }, [new Dictionary<string, double> { ["bonus"] = 2 }, new Dictionary<string, double> { ["bonus"] = 5 }]);
        AddTraitViewModel traits = new([brave]);
        List<string> changed = [];
        traits.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);
        traits.Description.Should().BeNull();

        traits.Selected = brave;

        traits.Description.Should().Contain("+2 morale", "a trait shows its level one numbers").And.NotContain("::");
        changed.Should().Contain(nameof(AddTraitViewModel.Description));
    }

    [Fact]
    public void AddItem_CardFollowsTheSelectionStarsAndLevel()
    {
        Item bow = new("Bow1", "Bow", "Bow", new IconRef("icons.png", 0, 0, 32, 32), 1, 3, "A bow.", [new ItemStat("Dexterity", 10, 100)], 3) { TypeName = "Bow", Price = 100 };
        Item apple = new("Apple", "Apple", "Food", new IconRef("icons.png", 0, 0, 32, 32), 1, 1) { TypeName = "Food" };
        AddItemViewModel items = new([bow, apple], Substitute.For<IItemIconProvider>());
        items.Details.Should().BeNull();
        items.Results.Select(c => c.Line).Should().Equal("Food", "Bow · Legendary");
        List<string> changed = [];
        items.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        items.Selected = items.Results.Last();
        string plain = items.Details!.Facts[0].Value;
        changed.Clear();
        items.Quality = 3;
        items.Level = 17;

        changed.Count(p => p == nameof(AddItemViewModel.Details)).Should().Be(2);
        items.Details.Facts[0].Value.Should().NotBe(plain);
        items.Details.Facts.Select(f => f.Name).Should().Equal("Dexterity", "Required level", "Weight", "Base price");

        double bowHeight = items.Details.IconHeight;

        items.Selected = items.Results.First();
        items.Details.Facts.Should().BeEmpty("an apple has no stars, level or stats");
        items.Details.IconHeight.Should().Be(bowHeight / 3, "the pictures keep the sizes of the chest");
    }

    [Fact]
    public void PlayerScopedPage_OffersTheSwitcherOnlyAboveOnePlayer_AndTellsWhenOneIsPicked()
    {
        Page page = new();
        page.Add("Host");
        page.Refresh();
        page.HasPlayers.Should().BeFalse();

        page.Add("Guest");
        page.Refresh();
        page.HasPlayers.Should().BeTrue();

        page.SelectedPlayer = page.Players[1];
        page.SelectedPlayer = page.Players[1];
        page.Seen.Should().ContainSingle().Which.Should().BeSameAs(page.Players[1]);
    }

    private static Trait Trait(string name) => new(name, name, null, 1, true, []);

    private sealed class Page : PlayerScopedViewModel<Seat>
    {
        public List<Seat?> Seen { get; } = [];

        public void Add(string name) => Players.Add(new Seat(Players.Count, name));

        public void Refresh() => PlayersChanged();

        protected override void OnPlayerSelected(Seat? player) => Seen.Add(player);
    }

    private sealed record Seat(int PlayerUid, string Name) : IPlayerScoped;
}
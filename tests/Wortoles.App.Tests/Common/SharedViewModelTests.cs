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
    public void Pickers_DescribeTheSelection()
    {
        Trait brave = new("Brave", "Brave", "Brave: +::bonus:: morale", 3, true, [], new Dictionary<string, double> { ["bonus"] = 9 }, [new Dictionary<string, double> { ["bonus"] = 2 }, new Dictionary<string, double> { ["bonus"] = 5 }]);
        AddTraitViewModel traits = new([brave]);
        List<string> changed = [];
        traits.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);
        traits.Description.Should().BeNull();

        traits.Selected = brave;

        traits.Description.Should().Contain("+2 morale", "a trait shows its level one numbers").And.NotContain("::");
        traits.HasStats.Should().BeFalse();
        changed.Should().Contain(nameof(AddTraitViewModel.Description));

        Item sword = new("Sword1", "Sword", "Sword", new IconRef("icons.png", 0, 0, 32, 32), 1, 3, "A plain blade.", [new ItemStat("MaxHealth", 5, 1), new ItemStat("Power", 2, 0)]);
        AddItemViewModel items = new([sword], Substitute.For<IItemIconProvider>());
        (items.Description, items.HasStats).Should().Be((null, false));

        items.Selected = items.Results.Single();

        items.Description.Should().Be("A plain blade.");
        items.Stats.Should().Equal("Max Health 5 (scales +1)", "Power 2");
        items.HasStats.Should().BeTrue();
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
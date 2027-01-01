using Wortoles.App.Pages.Compendium;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Ways;
using Wortoles.App.Shell;
using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Compendium;

public sealed class CompendiumSaveTests : MainViewModelTestBase
{
    [Fact]
    public async Task KnowledgePoints_ASaveThatNeverHadAnyGetsAnEntry_WhenYouRaiseThemAndSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ResourceRow points = vm.Wallet.Resources.Single(r => r.Kind == "Knowledge");
        points.IsNew.Should().BeTrue("the save has no Knowledge entry yet");
        points.Count.Should().Be(0);
        vm.Editor.IsDirty.Should().BeFalse();

        points.Count = 25;
        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        Saved().Campaign.Wallet.Resources.Single(r => r.Kind == "Knowledge").Count.Should().Be(25);
        points = vm.Wallet.Resources.Single(r => r.Kind == "Knowledge");
        points.IsNew.Should().BeFalse("it is a real entry after the re-read");
        points.Count.Should().Be(25);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task CompendiumTab_ClosedInTheGame_StaysClosedUntilYouDiscoverItOrUnlockItsRecipes()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        CompendiumTab workshop = vm.Compendium.SelectedPlayer!.Tabs.Single(t => t.Tool.Id == "Workshop");
        workshop.IsDiscovered.Should().BeTrue();
        vm.Compendium.SelectedPlayer.Tabs.Single(t => t.Tool.Id == "Knowledge").CanDiscover.Should().BeFalse("the game always shows Knowledge");

        workshop.IsDiscovered = false;
        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        Saved().Campaign.Host.Compendium!.UnlockedTools.Should().NotContain("Workshop");
        workshop = vm.Compendium.SelectedPlayer!.Tabs.Single(t => t.Tool.Id == "Workshop");
        workshop.IsDiscovered.Should().BeFalse();
        workshop.IsHidden.Should().BeTrue();
        vm.Editor.IsDirty.Should().BeFalse();

        workshop.UnlockAllCommand.Execute(null);
        workshop.IsDiscovered.Should().BeTrue("recipes in a tab the game hides are no use");
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Saved().Campaign.Host.Compendium!.UnlockedTools.Should().Contain("Workshop");
    }

    [Fact]
    public async Task Knowledge_ForgottenInTheCompendium_ShowsOnTheWaysPage()
    {
        GameCatalog game = TestDoubles.FakeGame([new Way("PathMight", "Might", null, null, [], [new Knowledge("RunAbility", "Run", null, null, [])], [])]);
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, game);
        KnowledgeRow run = vm.Ways.SelectedPlayer!.Ways.Single().Knowledge.Single();
        run.IsLearned.Should().BeTrue();
        int notices = 0;
        run.PropertyChanged += (_, _) => notices++;

        CompendiumTab tab = vm.Compendium.SelectedTab!;
        tab.Rows.Single(r => r.Recipe.Item == "EnduranceTraining").LearnCommand.Execute(null);
        tab.Rows.Single(r => r.Recipe.Item == "RunAbility").LearnCommand.Execute(null);

        run.IsLearned.Should().BeFalse();
        notices.Should().BeGreaterThan(0, "the page was already built");
    }

    [Fact]
    public async Task DiscoverAll_OpensEveryTabTheGameCanHide()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        List<CompendiumTab> tabs = [.. vm.Compendium.SelectedPlayer!.Tabs.Where(t => t.CanDiscover)];
        tabs.ForEach(t => t.IsDiscovered = false);
        tabs.Should().OnlyContain(t => t.IsHidden);

        vm.Compendium.DiscoverAllCommand.Execute(null);

        tabs.Should().OnlyContain(t => t.IsDiscovered);
        vm.Editor.IsDirty.Should().BeFalse("every tab is back as the save had it");
    }
}
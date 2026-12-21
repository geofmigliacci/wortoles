using System.Collections.Specialized;

using Wortoles.App.Pages.Compendium;
using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Compendium;

public class CompendiumViewModelTests
{
    [Fact]
    public async Task Loads_OneTabPerTool_WithTheRecipesInTitledSections_OrAMessageWithoutACompendium()
    {
        CompendiumViewModel vm = await Loaded(Open());

        vm.HasCompendium.Should().BeTrue();
        vm.NoData.Should().BeNull();
        vm.SelectedPlayer!.Tabs.Select(t => t.Name).Should().Equal("Knowledge", "Workshop");
        vm.SelectedTab!.Name.Should().Be("Knowledge");
        vm.SelectedTab.Items.OfType<RecipeSection>().Select(s => s.Name).Should().Equal("Group KnowledgeBase", "Group KnowledgeAdvanced");
        vm.SelectedPlayer.Tabs[1].Total.Should().Be(1);

        await vm.LoadAsync(null, null);

        vm.HasCompendium.Should().BeFalse();
        (vm.NoData!.Title, vm.NoData.Command).Should().Be(("No Compendium data", null));
        vm.Players.Should().BeEmpty();
    }

    [Fact]
    public async Task Commands_AreBlockedByPrerequisites_AndLockOnlyMovesBetweenUnknownAndUnlocked()
    {
        CompendiumViewModel vm = await Loaded(Open());
        CompendiumTab tab = vm.SelectedTab!;
        RecipeRow run = Row(tab, "RunAbility");
        RecipeRow endurance = Row(tab, "EnduranceTraining");
        run.State.Should().Be(RecipeState.Learned);
        endurance.State.Should().Be(RecipeState.Learned);

        run.Why.Should().Be("EnduranceTraining needs it");
        run.LearnCommand.CanExecute(null).Should().BeFalse();
        endurance.LearnCommand.Execute(null);
        endurance.State.Should().Be(RecipeState.Unlocked);
        run.LearnCommand.Execute(null);
        run.State.Should().Be(RecipeState.Unlocked);
        endurance.Why.Should().Be("Requires RunAbility");
        endurance.LearnCommand.CanExecute(null).Should().BeFalse();
        run.LearnCommand.Execute(null);
        endurance.LearnCommand.CanExecute(null).Should().BeTrue();

        RecipeRow piton = Row(vm.SelectedPlayer!.Tabs[1], "Piton");
        piton.State.Should().Be(RecipeState.Unknown);
        piton.LockCommand.Execute(null);
        piton.State.Should().Be(RecipeState.Unlocked);
        piton.LockText.Should().Be("Lock");
        piton.LockCommand.Execute(null);
        piton.State.Should().Be(RecipeState.Unknown);
        piton.LearnCommand.Execute(null);
        piton.LockCommand.CanExecute(null).Should().BeFalse();
    }

    [Fact]
    public async Task Notes_SayWhyItIsBlocked_AndWhatTheSaveKnows_AndOnlyHardToGetRecipesAreDimmed()
    {
        CompendiumViewModel vm = await Loaded(Open());
        RecipeRow run = Row(vm.SelectedTab!, "RunAbility");
        RecipeRow piton = Row(vm.SelectedPlayer!.Tabs[1], "Piton");

        run.Note.Should().Be("EnduranceTraining needs it", "a blocked forget is explained");
        run.Note.Should().NotContain("Crafted", "knowledge is not crafted");
        piton.IsDimmed.Should().BeFalse("a free first-level recipe is known from the start");
        piton.Note.Should().Be("Known from the start · Crafted");

        vm.SelectedTab!.ResetAllCommand.Execute(null);
        run.IsDimmed.Should().BeTrue();
        run.Note.Should().BeNull();
    }

    [Fact]
    public async Task BulkActions_LearnInPrerequisiteOrder_Unlock_AndReset()
    {
        CompendiumViewModel vm = await Loaded(Open());
        CompendiumTab tab = vm.SelectedTab!;

        tab.ResetAllCommand.Execute(null);
        tab.LearnedCount.Should().Be(0);
        tab.Rows.Should().OnlyContain(r => r.IsUnknown);

        tab.UnlockAllCommand.Execute(null);
        tab.Rows.Should().OnlyContain(r => r.State == RecipeState.Unlocked);

        tab.LearnAllCommand.Execute(null);
        tab.LearnedCount.Should().Be(2);
        tab.ProgressText.Should().Be("2/2 learned");
        tab.Percent.Should().Be(100);
    }

    [Fact]
    public async Task HideUnknown_AndSearch_NarrowTheSections_ButKeepWhatIsKnownFromTheStart()
    {
        CompendiumViewModel vm = await Loaded(Open());
        CompendiumTab tab = vm.SelectedTab!;
        Row(tab, "EnduranceTraining").LearnCommand.Execute(null);
        Row(tab, "EnduranceTraining").LockCommand.CanExecute(null).Should().BeTrue();
        Row(tab, "EnduranceTraining").LockCommand.Execute(null);

        vm.HideUnknown = true;
        tab.Items.OfType<RecipeRow>().Select(r => r.Recipe.Item).Should().Equal("RunAbility");

        vm.HideUnknown = false;
        vm.Search = "endur";
        tab.Items.OfType<RecipeRow>().Select(r => r.Recipe.Item).Should().Equal("EnduranceTraining");

        vm.Search = string.Empty;
        vm.SelectedTab = vm.SelectedPlayer!.Tabs[1];
        RecipeRow piton = Row(vm.SelectedTab, "Piton");
        (piton.IsUnknown, piton.IsDimmed).Should().Be((true, false));
        vm.HideUnknown = true;
        vm.SelectedTab.Items.OfType<RecipeRow>().Should().Contain(piton);
    }

    [Fact]
    public async Task HideLearned_ShowsWhatIsLeftToLearn_AndFollowsAnEdit()
    {
        CompendiumViewModel vm = await Loaded(Open());
        CompendiumTab tab = vm.SelectedTab!;
        tab.ResetAllCommand.Execute(null);
        vm.HideLearned = true;
        tab.Items.OfType<RecipeRow>().Select(r => r.Recipe.Item).Should().Equal("RunAbility", "EnduranceTraining");

        Row(tab, "RunAbility").LearnCommand.Execute(null);
        tab.Items.OfType<RecipeRow>().Select(r => r.Recipe.Item).Should().Equal("EnduranceTraining");

        vm.HideUnknown = true;
        (vm.Notice!.Title, vm.Notice.Message).Should().Be(("Nothing to learn among what is known", "Unknown and learned recipes are hidden."));
        vm.HideUnknown = false;

        tab.LearnAllCommand.Execute(null);
        (vm.Notice!.Title, vm.Notice.Message).Should().Be(("Everything in this tab is learned", "Learned recipes are hidden."));
        vm.Notice.Command!.Execute(null);
        vm.HideLearned.Should().BeFalse();
        tab.Items.OfType<RecipeRow>().Should().HaveCount(2);
    }

    [Fact]
    public async Task Filters_ThatLeaveNothing_SaySo_AndTheButtonShowsEverythingAgain()
    {
        CompendiumViewModel vm = await Loaded(Open());
        vm.Notice.Should().BeNull();

        vm.Search = "zzz-nothing";
        (vm.Notice!.Title, vm.Notice.Action).Should().Be(("No result for \"zzz-nothing\"", "Clear search"));
        vm.Notice.Command!.Execute(null);
        vm.Search.Should().BeEmpty();
        vm.Notice.Should().BeNull();

        vm.SelectedTab!.ResetAllCommand.Execute(null);
        vm.HideUnknown = true;
        (vm.Notice!.Title, vm.Notice.Action).Should().Be(("Nothing known in this tab", "Show all"));
        vm.Notice.Command!.Execute(null);
        vm.HideUnknown.Should().BeFalse();
        vm.Notice.Should().BeNull();
    }

    [Fact]
    public async Task Filters_NeverResetTheList_SoTheCardsThatStayAreKept()
    {
        CompendiumViewModel vm = await Loaded(Open(TestGame.Data));
        CompendiumTab tab = vm.SelectedPlayer!.Tabs.Where(t => t.CanDiscover).MaxBy(t => t.Total)!;
        vm.SelectedTab = tab;
        List<CompendiumEntry> all = [.. tab.Items];
        List<NotifyCollectionChangedEventArgs> changes = [];
        tab.Items.CollectionChanged += (_, e) => changes.Add(e);

        vm.Search = "no recipe has this name";
        tab.Items.Should().BeEmpty();
        vm.Search = string.Empty;
        tab.Items.Should().Equal(all);
        vm.HideUnknown = true;

        changes.Should().NotContain(e => e.Action == NotifyCollectionChangedAction.Reset);
        changes.Clear();
        tab.IsDiscovered = !tab.IsDiscovered;
        changes.Should().BeEmpty("the same cards are shown, so none is touched");

        vm.HideUnknown = false;
        tab.Items.Should().Equal(all);
        changes.Should().OnlyContain(e => e.Action == NotifyCollectionChangedAction.Add, "the cards already shown stay");
    }

    [Fact]
    public async Task Edits_AreAnnounced_AndSavedWithTheDocument()
    {
        SaveDocument doc = Open();
        CompendiumViewModel vm = await Loaded(doc);
        int changes = 0;
        vm.EditsChanged += () => changes++;
        doc.HasChanges.Should().BeFalse();
        RecipeRow piton = Row(vm.SelectedPlayer!.Tabs[1], "Piton");
        RecipeRow endurance = Row(vm.SelectedTab!, "EnduranceTraining");

        piton.LearnCommand.Execute(null);
        endurance.LearnCommand.Execute(null);

        doc.HasChanges.Should().BeTrue();
        changes.Should().Be(2);
        SaveDocument saved = Fixtures.RoundTrip(doc);
        saved.Campaign.Host.Compendium!.Status["Piton"].Should().Be(RecipeState.Learned);
        saved.Campaign.Host.Compendium!.Status["EnduranceTraining"].Should().Be(RecipeState.Unlocked);
        saved.Campaign.Host.Learnt.Should().NotContain("EnduranceTraining", "forgetting a Knowledge recipe also removes it from the learned list");
        saved.Campaign.Host.Learnt.Should().Contain("RunAbility");
    }

    private static SaveDocument Open(GameCatalog? game = null) => new(Fixtures.Read(Fixtures.ThreePlayers), new ObjectWalker(), game ?? TestDoubles.FakeGame());

    private static async Task<CompendiumViewModel> Loaded(SaveDocument doc)
    {
        CompendiumViewModel vm = new(Substitute.For<IItemIconProvider>());
        await vm.LoadAsync(doc.Campaign, doc.Catalog);
        return vm;
    }

    private static RecipeRow Row(CompendiumTab tab, string item) => tab.Rows.Single(r => r.Recipe.Item == item);
}
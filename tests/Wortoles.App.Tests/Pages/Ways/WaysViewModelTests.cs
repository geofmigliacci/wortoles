using Wortoles.App.Pages.Ways;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Ways;

public sealed class WaysViewModelTests : MainViewModelTestBase
{
    [Fact]
    public async Task Ways_SaySo_WhenTheSaveHasNone()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        vm.Ways.NoData.Should().BeNull();
        List<string?> raised = [];
        vm.Ways.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        await vm.Ways.LoadAsync(null, null);

        (vm.Ways.NoData!.Title, vm.Ways.NoData.Command).Should().Be(("No Ways data", null));
        raised.Should().Contain("NoData");
    }

    [Fact]
    public async Task Ways_LevelPointsAndPrerequisites_AreEnforced_AndSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        WayRow might = vm.Ways.Players.Should().ContainSingle().Which.Ways.Should().ContainSingle().Which;
        KnowledgeRow a = might.Knowledge[0];
        KnowledgeRow b = might.Knowledge[1];

        might.Level = 3;
        b.Why.Should().Be("Requires Alpha");
        a.ToggleCommand.Execute(null);
        b.ToggleCommand.Execute(null);
        (a.IsLearned && b.IsLearned).Should().BeTrue();
        a.Why.Should().Be("Beta needs it");
        might.Level = 1;
        might.Level.Should().Be(3);
        might.Xp = 999;
        might.Xp.Should().Be(14);
        vm.Editor.IsDirty.Should().BeTrue();

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        WayRow after = vm.Ways.Players.Should().ContainSingle().Which.Ways.Should().ContainSingle().Which;
        (after.Level, after.Xp).Should().Be((3, 14));
        after.Knowledge.Should().OnlyContain(k => k.IsLearned);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Ways_CompletingAChallenge_UpdatesItsRowAndTheWay()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        WayRow might = vm.Ways.Players.Should().ContainSingle().Which.Ways.Should().ContainSingle().Which;
        ChallengeRow smith = might.Challenges[0];
        smith.HasCounter.Should().BeTrue();
        might.Level = 3;
        might.Xp = 14;

        smith.Current = 5;

        smith.Current.Should().Be(0);
        (might.Level, might.Xp).Should().Be((4, 0));
        smith.Note.Should().Contain("Completed 1x");
        vm.Editor.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task WayRow_CountsItsLearnedKnowledge_AsItIsLearnedAndForgotten()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        WayRow might = vm.Ways.Players.Should().ContainSingle().Which.Ways.Should().ContainSingle().Which;
        List<string?> raised = [];
        might.PropertyChanged += (_, e) => raised.Add(e.PropertyName);
        might.Level = 3;
        might.KnowledgeProgress.Should().Be("0/2 learned");

        might.Knowledge[0].ToggleCommand.Execute(null);
        might.KnowledgeProgress.Should().Be("1/2 learned");
        raised.Should().Contain(nameof(WayRow.KnowledgeProgress));

        might.Knowledge[0].ToggleCommand.Execute(null);
        might.KnowledgeProgress.Should().Be("0/2 learned");
    }

    [Fact]
    public async Task Way_IsCompletedOnlyAtTheLastLevel_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        WayRow might = vm.Ways.Players[0].Ways[0];
        might.Level = 3;
        might.Xp = 7;
        (might.XpText, might.XpPercent).Should().Be(($"7/{might.XpMax + 1} XP", 100.0 * 7 / (might.XpMax + 1)));

        might.Completed = true;
        might.Completed.Should().BeFalse();
        might.CompletedTip.Should().StartWith("Needs level");

        might.Level = 99;
        might.Completed = true;
        might.Completed.Should().BeTrue();
        might.CompletedTip.Should().StartWith("As if");
        (might.XpText, might.XpPercent).Should().Be(("7 XP (max level)", 100));
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Ways.Players[0].Ways[0].Completed.Should().BeTrue();
    }

    [Fact]
    public async Task Knowledge_ThatIsLocked_CannotBeLearned()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        KnowledgeRow beta = vm.Ways.Players[0].Ways[0].Knowledge[1];

        beta.ToggleCommand.Execute(null);

        (beta.IsLocked, beta.IsLearned, beta.ActionText).Should().Be((true, false, "Learn"));
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Challenge_ShowsItsTierAndProgress()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        ChallengeRow smith = vm.Ways.Players[0].Ways[0].Challenges[0];

        smith.Current = 2;

        (smith.TierText, smith.Text, smith.Percent).Should().Be(("Tier I", "2/5", 40));
    }

    [Fact]
    public async Task Challenge_ThatCountsInSteps_HasNoGoalToShow()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ChallengeRow[] challenges = [.. vm.Ways.Players[0].Ways.SelectMany(w => w.Challenges)];

        challenges.First(c => c.Name == "Inseparable").HasGoal.Should().BeFalse("its target is only the first step");
        challenges.First(c => c.Name == "Blacksmith I").HasGoal.Should().BeTrue();
    }

    [Fact]
    public async Task WayRow_ShowsItsDefinition_ItsPointsAndWhichRewardsAreReached()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        PlayerWaysView player = vm.Ways.Players.Should().ContainSingle().Which;
        WayRow might = player.Ways.Should().ContainSingle().Which;
        might.Level = 3;

        (might.Name, might.Description, might.LevelText).Should().Be(("Might", "The way of strength", "Level 3"));
        might.PointsText.Should().StartWith("Way points:");
        might.Rewards.Select(r => (r.Display, r.Reached)).Should().Equal(("Level 2: Sturdy - More health", true), ("Level 5: A second wind", false));

        might.SelectCommand.Execute(null);
        might.Knowledge[1].Name.Should().Be("Beta");
        might.Knowledge[1].Description.Should().BeNull();
        might.Knowledge[1].IsBlocked.Should().BeTrue();
        might.Knowledge[0].IsBlocked.Should().BeFalse();
    }
}
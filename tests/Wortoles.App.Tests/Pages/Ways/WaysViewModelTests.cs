using Wortoles.App.Pages.Ways;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Ways;

public sealed class WaysViewModelTests : MainViewModelTestBase
{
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
        vm.IsDirty.Should().BeTrue();

        await vm.SaveCommand.ExecuteAsync(null);

        WayRow after = vm.Ways.Players.Should().ContainSingle().Which.Ways.Should().ContainSingle().Which;
        (after.Level, after.Xp).Should().Be((3, 14));
        after.Knowledge.Should().OnlyContain(k => k.IsLearned);
        vm.IsDirty.Should().BeFalse();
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
        vm.IsDirty.Should().BeTrue();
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
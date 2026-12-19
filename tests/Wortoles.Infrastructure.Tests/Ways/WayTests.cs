using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Ways;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Ways;

public class WayTests
{
    private static readonly Way Might = new("PathMight", "Might", null, null, [],
    [
        new Knowledge("A", "Alpha", null, null, []),
        new Knowledge("B", "Beta", null, null, ["A"]),
        new Knowledge("C", "Gamma", null, null, []),
    ], []);

    [Fact]
    public void LevelAndXp_RoundTrip_AndKeepOtherWays()
    {
        SaveDocument d = Open();
        (int, int) other = (Get(d, "PathTrade").Level, Get(d, "PathTrade").Xp);

        Get(d, "PathMight").Level = 9;
        Get(d, "PathMight").Xp = 12;
        SaveDocument after = Fixtures.RoundTrip(d);

        (Get(after, "PathMight").Level, Get(after, "PathMight").Xp).Should().Be((9, 12));
        (Get(after, "PathTrade").Level, Get(after, "PathTrade").Xp).Should().Be(other);
    }

    [Fact]
    public void RefusesWhatTheGameCannotHold()
    {
        PlayerWay way = Get(Open(), "PathMight");

        FluentActions.Invoking(() => way.Level = 13).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => way.Level = 0).Should().Throw<ArgumentOutOfRangeException>();
        way.Level = 3;
        FluentActions.Invoking(() => way.Xp = WayRules.XpToNext(3)).Should().Throw<ArgumentOutOfRangeException>();
        way.Level = WayRules.MaxLevel;
        way.Xp = 500;
        way.Level = 2;
        way.Xp.Should().Be(WayRules.XpToNext(2) - 1, "a lower level caps the xp inside it");
    }

    [Fact]
    public void ChallengeAdvance_RoundTrips_AndRefusesNegatives()
    {
        SaveDocument d = Open();
        PlayerChallenge c = Counted(d);
        int total = c.Total;

        c.Advance(c.Current + 7);
        PlayerChallenge after = Fixtures.RoundTrip(d).Campaign.Host.Ways.SelectMany(w => w.Challenges).Single(x => x.Challenge.Id == c.Challenge.Id);

        c.Total.Should().Be(total + 7);
        (after.Current, after.Total).Should().Be((c.Current, c.Total));
        c.Invoking(x => x.Advance(-1)).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ChallengeAdvance_IsRefused_WhenTheGameHasNotStartedCounting()
    {
        SaveDocument d = Open();
        PlayerChallenge fresh = d.Campaign.Players.SelectMany(p => p.Ways).SelectMany(w => w.Challenges).First(c => !c.HasCounter);

        fresh.Invoking(c => c.Advance(1)).Should().Throw<NotSupportedException>().WithMessage("*no counter*");
        d.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void ChallengeAdvance_CompletesLikeTheGame_AndGivesTheWayXp()
    {
        SaveDocument d = Open();
        PlayerWay way = d.Campaign.Host.Ways.First(w => w.Level < 5 && w.Challenges.Any(c => c.HasCounter && !c.Challenge.Steps && c.Challenge.Target > 0));
        PlayerChallenge c = way.Challenges.First(x => x.HasCounter && !x.Challenge.Steps && x.Challenge.Target > 0);
        (int level, int xp, int total) = (way.Level, way.Xp, c.Total);

        c.Advance(c.Challenge.Target);

        c.Current.Should().Be(0);
        c.Completions.Should().Be(1);
        c.Total.Should().BeGreaterThan(total);
        (way.Level, way.Xp).Should().Be(WayRules.AddXp(level, xp, c.Challenge.Tier));
    }

    [Fact]
    public void LearnAndForget_FollowTheWaysRules()
    {
        SaveDocument d = Open();
        PlayerWay way = Get(d, "PathMight");
        way.Level = WayRules.MaxLevel;
        Knowledge knowledge = way.Way.Knowledge.First(k => way.WhyNotLearn(k) is null);
        int spent = way.Spent;

        way.Learn(knowledge);
        way.IsLearned(knowledge).Should().BeTrue();
        way.Spent.Should().Be(spent + 1);
        way.Invoking(w => w.Learn(knowledge)).Should().Throw<InvalidOperationException>();

        way.Forget(knowledge);
        way.Spent.Should().Be(spent);
    }

    [Fact]
    public void ARequirementFromTheCompendium_IsNamedWithItsPlace()
    {
        SaveDocument d = Open();
        PlayerWay way = Get(d, "PathMight");
        Knowledge bravest = way.Way.Knowledge.Single(k => k.Id == "ActionPointBonus2");
        way.Forget(bravest);
        d.Campaign.Host.Compendium!.SetState("ActionPointBonus1", RecipeState.Unknown);

        way.WhyNotLearn(bravest).Should().Be("Requires Feat Makers (Compendium, Knowledge tab)");
    }

    [Fact]
    public void Completing_NeedsTheLastLevel_PaysTheLastKnowledge_AndIsSaved()
    {
        SaveDocument d = Open();
        PlayerWay way = Get(d, "PathCrime");
        way.Invoking(w => w.Completed = true).Should().Throw<InvalidOperationException>();

        way.Level = WayRules.MaxLevel;
        way.Completed = true;
        d.Campaign.Host.Compendium!.SetState("Cunning", RecipeState.Learned); // two Crime knowledge need it
        while (way.Way.Knowledge.FirstOrDefault(k => way.WhyNotLearn(k) is null) is { } next)
        {
            way.Learn(next);
        }

        way.Spent.Should().Be(way.Knowledge.Count);
        way.Invoking(w => w.Completed = false).Should().Throw<InvalidOperationException>();
        way.Invoking(w => w.Level = WayRules.MaxLevel - 1).Should().Throw<ArgumentOutOfRangeException>();
        PlayerWay after = Get(Fixtures.RoundTrip(d), "PathCrime");
        (after.Completed, after.Spent).Should().Be((true, way.Knowledge.Count));
    }

    [Fact]
    public void Rules_OnePointPerLevelAboveOne_AndPrerequisites()
    {
        (WayRules.Points(1, false), WayRules.Points(6, false), WayRules.Points(12, true)).Should().Be((0, 5, 12));

        WayProgress level2 = new("PathMight", 2, 0, false);
        WayRules.WhyNotLearn(Might, Might.Knowledge[1], [], level2).Should().Be("Requires Alpha");
        WayRules.WhyNotLearn(Might, Might.Knowledge[0], [], level2).Should().BeNull();
        WayRules.WhyNotLearn(Might, Might.Knowledge[2], ["A"], level2).Should().Be("No Way point left");
        WayRules.WhyNotLearn(Might, Might.Knowledge[0], ["A"], level2).Should().Be("Already learned");
        WayRules.WhyNotForget(Might, Might.Knowledge[0], ["A", "B"]).Should().Be("Beta needs it");
        WayRules.WhyNotForget(Might, Might.Knowledge[1], ["A", "B"]).Should().BeNull();
    }

    [Fact]
    public void Rules_CompletingGivesTierXp_AndXpLevelsTheWayUp()
    {
        WayRules.Complete(3, 5, 2).Should().Be((3, 0, 0));
        WayRules.Complete(5, 5, 2).Should().Be((0, 1, 2));
        WayRules.Complete(17, 5, 3).Should().Be((2, 3, 9));
        WayRules.Complete(4, 0, 1).Should().Be((4, 0, 0));

        WayRules.AddXp(1, 3, 5).Should().Be((2, 3));
        WayRules.AddXp(2, 9, 17).Should().Be((4, 1));
        WayRules.AddXp(12, 30, 10).Should().Be((12, 40), "the last level keeps the xp");
        WayRules.AddXp(11, 50, 12).Should().Be((12, 7));
    }

    private static PlayerWay Get(SaveDocument d, string id) => d.Campaign.Host.Ways.Single(w => w.Id == id);

    private static PlayerChallenge Counted(SaveDocument d) => d.Campaign.Host.Ways.SelectMany(w => w.Challenges).First(c => c.HasCounter);

    private static SaveDocument Open() => Fixtures.Open(Fixtures.ThreePlayers);
}
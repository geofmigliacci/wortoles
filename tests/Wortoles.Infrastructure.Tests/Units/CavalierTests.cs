using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class CavalierTests
{
    private static readonly Goal Upgrade = new("HorsemanSkilltree13_upgrade", [new GoalCond("Unit_TurnsEnded", 1, [new GoalCond("Unit_AdjacentEnemies", 2, [])])]);
    private static readonly CavalierSkill SteelBulwark = new("SteelBulwark", "HorsemanSkilltree13", Upgrade);
    private static readonly CavalierSkill CrucialPrep = new("CrucialPrep");
    private static readonly CavalierSkill StrategicStrike = new("StrategicStrike");

    [Fact]
    public void Units_ReadTheCavalierProgress_OfRidersOnly()
    {
        SaveDocument d = Open();

        Cavalier thibenald = Working(d).Cavalier!;
        thibenald.Unlocked.Should().Equal("CrucialPrep", "StrategicStrike");
        thibenald.Active.Should().Equal("CrucialPrep", "StrategicStrike");
        (thibenald.Selected, thibenald.Objective!.Id).Should().Be(("SteelBulwark", "HorsemanSkilltree13"));
        d.Campaign.Units.Count(u => u.Cavalier is not null).Should().BeGreaterThan(1);
        d.Campaign.Units.Where(u => u.Cavalier is not null && u.Uid != Working(d).Uid).Should().OnlyContain(u => u.Cavalier!.Objective == null && u.Cavalier.Unlocked.Count == 0);
        d.Campaign.Units.Should().Contain(u => u.Cavalier == null);
    }

    [Fact]
    public void UnlockingTheSkillOfTheCurrentObjective_CompletesItLikeTheGame()
    {
        SaveDocument d = Open();
        int uid = Working(d).Uid;

        Rider(d, uid).SetUnlocked([CrucialPrep, StrategicStrike, SteelBulwark]);
        SaveDocument after = Fixtures.RoundTrip(d);

        Cavalier c = Rider(after, uid);
        c.Unlocked.Should().Equal("CrucialPrep", "StrategicStrike", "SteelBulwark");
        c.Active.Should().Equal("CrucialPrep", "StrategicStrike", "SteelBulwark");
        (c.Selected, c.Objective!.Id).Should().Be(("SteelBulwark", "HorsemanSkilltree13_upgrade"));
        ConditionValues(d.File).Should().Equal(1f, 1f);
        ConditionValues(after.File).Should().Equal(2f, 1f);
        Fixtures.Walk(after.File).Objects.Count.Should().Be(Fixtures.Walk(d.File).Objects.Count);
        after.Campaign.Units.Where(u => u.Uid != uid).Select(u => string.Join(' ', u.Cavalier?.Unlocked ?? []))
            .Should().Equal(d.Campaign.Units.Where(u => u.Uid != uid).Select(u => string.Join(' ', u.Cavalier?.Unlocked ?? [])));
    }

    /// <summary>The public way in takes the objective from the game data.</summary>
    [Fact]
    public void Unlock_UsesTheGamesObjectives_AndLockTakesItBackBeforeSaving()
    {
        SaveDocument d = Open();
        Cavalier rider = Working(d).Cavalier!;

        rider.Unlock("SteelBulwark");
        rider.Objective!.Id.Should().Be("HorsemanSkilltree13_upgrade");
        d.HasChanges.Should().BeTrue();

        rider.Lock("SteelBulwark");
        rider.Objective.Id.Should().Be("HorsemanSkilltree13");
        d.HasChanges.Should().BeFalse();
        rider.Invoking(r => r.Lock("CrucialPrep")).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ASkillThatIsNotTheCurrentObjectives_IsOnlyUnlocked()
    {
        SaveDocument d = Open();
        int working = Working(d).Uid;
        int idle = d.Campaign.Units.First(u => u.Cavalier is { Objective: null }).Uid;
        CavalierSkill momentum = new("PreciseMomentum", "HorsemanSkilltree21", Upgrade);

        Rider(d, working).SetUnlocked([CrucialPrep, StrategicStrike, momentum]);
        Rider(d, idle).SetUnlocked([momentum]);
        SaveDocument after = Fixtures.RoundTrip(d);

        Rider(after, working).Unlocked.Should().Equal("CrucialPrep", "StrategicStrike", "PreciseMomentum");
        Rider(after, working).Objective!.Id.Should().Be("HorsemanSkilltree13");
        Rider(after, idle).Unlocked.Should().Equal("PreciseMomentum");
        Rider(after, idle).Active.Should().Equal("PreciseMomentum");
        Rider(after, idle).Objective.Should().BeNull();
    }

    [Fact]
    public void RefusesBadInput()
    {
        Cavalier rider = Working(Open()).Cavalier!;

        rider.Invoking(r => r.SetUnlocked([new CavalierSkill(" ")])).Should().Throw<ArgumentException>();
        rider.Invoking(r => r.SetUnlocked([CrucialPrep, CrucialPrep])).Should().Throw<ArgumentException>();
        Goal otherShape = new("X_upgrade", [new GoalCond("Unit_TurnsEnded", 1, [new GoalCond("Unit_AdjacentEnemies", 2, []), new GoalCond("Unit_Status", 3, [])])]);
        rider.Invoking(r => r.SetUnlocked([new CavalierSkill("SteelBulwark", "HorsemanSkilltree13", otherShape)])).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public async Task TiersAndObjectives_ComeFromTheGame()
    {
        Cavalier rider = Working(Open()).Cavalier!;
        GameCatalog data = await TestGame.LoadAsync();

        rider.Tiers.Select(t => t.Level).Should().BeInAscendingOrder().And.NotBeEmpty();
        rider.Tiers[0].Skills.Select(s => s.Id).Should().Equal("CrucialPrep", "StrategicStrike", "SteelBulwark", "EnragedCruelty", "ArrogantDomination");
        data.FindClass("Cuirassier")!.Goals["SteelBulwark"].Should().Equal("HorsemanSkilltree13", "HorsemanSkilltree13_upgrade");
        data.FindGoal("HorsemanSkilltree13_upgrade")!.Conds.Should().BeEquivalentTo(Upgrade.Conds);

        rider.ObjectiveOf("CrucialPrep").Should().Be("Deal damage when having at least 12 Momentum, 6 times");
        rider.ObjectiveOf("StrategicStrike").Should().Be("Deal damage when having more than 50% Stability, 8 times");
        rider.ObjectiveOf("PreciseMomentum").Should().Be("Inflict 12 critical hits");
        rider.Tiers.SelectMany(t => t.Skills).Select(s => rider.ObjectiveOf(s.Id)).Should().OnlyContain(o => o != null && !o.Contains("::") && !o.Contains('['));
    }

    private static SaveDocument Open() => Fixtures.Open(Fixtures.Cavalier);

    private static Unit Working(SaveDocument d) => d.Campaign.Units.Single(u => u.Cavalier?.Objective is not null);

    private static Cavalier Rider(SaveDocument d, int uid) => d.Campaign.Units.Single(u => u.Uid == uid).Cavalier!;

    private static List<object?> ConditionValues(Wortoles.Format.Container.SaveFile file) =>
        [.. Fixtures.Walk(file).Objects.Where(o => o.Class == "ConditionDesc").Select(o => o.Fields!["val"].Value)];
}
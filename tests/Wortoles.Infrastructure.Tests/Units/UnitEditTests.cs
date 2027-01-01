using Wortoles.Domain.Units;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class UnitEditTests
{
    [Fact]
    public void LevelAboveCap_IsRefused()
    {
        Unit unit = Open().Campaign.Units.First(u => u.InParty);

        unit.Level = 1;
        unit.Level = Unit.MaxLevel;
        FluentActions.Invoking(() => unit.Level = Unit.MaxLevel + 1).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => unit.Level = 0).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Rename_RoundTrips_ForTheWholeParty_AndMarksTheUnit(string fixture)
    {
        SaveDocument d = Fixtures.Open(fixture);
        Unit[] party = [.. d.Campaign.Units.Where(u => u.InParty)];
        foreach (Unit unit in party)
        {
            unit.Rename("Zoé Ours"); // two units can share a name
        }

        SaveDocument back = Fixtures.RoundTrip(d);

        back.Campaign.Units.Where(u => u.InParty).Should().HaveCount(party.Length).And.OnlyContain(u => u.Name == "Zoé Ours");
        SaveGraph graph = new(Fixtures.Walk(back.File));
        party.Should().OnlyContain(u => (graph[u.Uid].Get<int>("flags") & 2048) != 0);
        back.Campaign.Units.Where(u => !u.InParty).Select(u => u.Name).Should().Equal(d.Campaign.Units.Where(u => !u.InParty).Select(u => u.Name));
    }

    [Fact]
    public void Rename_OfTheCaseOnly_LeavesTheUnitUnmarked_AndABadNameIsRefused()
    {
        SaveDocument d = Fixtures.Open(Fixtures.Cavalier);
        Unit unit = d.Campaign.Units.First(u => u.InParty && u.Name == "Ricry");
        unit.Invoking(u => u.Rename("R.")).Should().Throw<ArgumentException>();
        d.HasChanges.Should().BeFalse();

        unit.Rename("RICRY");
        SaveDocument back = Fixtures.RoundTrip(d);

        Find(back, unit.Uid).Name.Should().Be("RICRY");
        (new SaveGraph(Fixtures.Walk(back.File))[unit.Uid].Get<int>("flags") & 2048).Should().Be(0);
    }

    [Fact]
    public void Upgrades_RoundTrip_AndOtherUnitsAreUntouched()
    {
        SaveDocument d = Open();
        Unit u = WithTraits(d);
        Unit other = d.Campaign.Units.First(x => x.InParty && x.Uid != u.Uid);
        List<UnitUpgrade> changed = [.. u.Upgrades, new UnitUpgrade("Dexterity", false, 5)];

        u.SetUpgrades(changed);
        SaveDocument back = Fixtures.RoundTrip(d);

        Find(back, u.Uid).Upgrades.Should().Equal(changed);
        Find(back, other.Uid).Upgrades.Should().Equal(other.Upgrades);
        Values(Find(back, other.Uid)).Should().Equal(Values(other));
    }

    [Fact]
    public void RefusesAnOutsizedBonus_AndSkillsOfAnotherClass()
    {
        SaveDocument d = Open();
        Unit unit = d.Campaign.Units.First(u => u.InParty && u.Skills is { Specializations.Count: > 0 });

        unit.Invoking(u => u.SetUpgrades([new UnitUpgrade("Strength", false, Unit.MaxBonus + 1)])).Should().Throw<ArgumentOutOfRangeException>();
        unit.Invoking(u => u.SetUpgrades([new UnitUpgrade(" ", false, 1)])).Should().Throw<ArgumentOutOfRangeException>();
        unit.Skills!.Invoking(s => s.Toggle("NoSuchSkill")).Should().Throw<ArgumentException>();
        unit.Skills!.Invoking(s => s.Specialize("Bear")).Should().Throw<ArgumentException>();
        d.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Traits_RemoveEditAndAdd_RoundTrip()
    {
        SaveDocument d = Open();
        Unit u = WithTraits(d);
        UnitTrait dropped = u.Traits[0];
        UnitTrait kept = u.Traits[1];

        u.Traits.Remove(dropped);
        kept.Level = kept.Level == 0 ? 0 : kept.Level + 1;
        kept.Xp = 7;
        u.Traits.Add("Glouton");
        SaveDocument back = Fixtures.RoundTrip(d);

        Unit after = Find(back, u.Uid);
        Values(after).Should().Equal(Values(u));
        after.Traits.Should().NotContain(t => t.Kind == dropped.Kind);
        Fixtures.Walk(back.File).Objects.Count.Should().Be(Fixtures.Walk(d.File).Objects.Count);
    }

    [Fact]
    public void Traits_AddToUnitWithNone_AndClear()
    {
        SaveDocument d = Open();
        Unit bare = d.Campaign.Units.First(x => x.Traits.Count == 0 && x.InParty);
        Unit full = WithTraits(d);

        bare.Traits.Add("Strong");
        foreach (UnitTrait trait in full.Traits.ToList())
        {
            full.Traits.Remove(trait);
        }

        SaveDocument back = Fixtures.RoundTrip(d);

        Find(back, bare.Uid).Traits.Select(t => t.Kind).Should().Equal("Strong");
        Find(back, full.Uid).Traits.Should().BeEmpty();
    }

    [Fact]
    public void Traits_Refuses_Duplicates_Conflicts_ForeignOnes_AndTheOnlyCopyOfOtherData()
    {
        SaveDocument d = Open();
        Unit auren = d.Campaign.Units.First(u => u.Name == "Auren");
        UnitTrait relationship = auren.Traits.Single(t => t.Kind == "Relationship");
        UnitTrait foreign = d.Campaign.Units.Where(x => x.Uid != auren.Uid).SelectMany(x => x.Traits).First(t => !t.IsPinned);

        relationship.IsPinned.Should().BeTrue();
        auren.Invoking(x => x.Traits.Remove(relationship)).Should().Throw<NotSupportedException>().WithMessage("*only copy*");
        auren.Invoking(x => x.Traits.Remove(foreign)).Should().Throw<ArgumentException>();
        auren.Invoking(x => x.Traits.Add("Relationship")).Should().Throw<ArgumentException>();

        Unit bare = d.Campaign.Units.First(x => x.InParty && x.Traits.Count == 0);
        bare.Traits.Add("Strong");
        bare.Invoking(x => x.Traits.Add("Sickly")).Should().Throw<NotSupportedException>().WithMessage("*cannot go with*");
    }

    [Fact]
    public void Jobs_Levels_RoundTrip_AndTheCurrentOnesTraitFollows()
    {
        SaveDocument d = Open();
        Unit u = d.Campaign.Units.First(x => x.InParty && x.Traits.Jobs.Count >= 2);
        UnitJob current = u.Traits.Jobs.Single(j => j.IsCurrent);
        UnitJob past = u.Traits.Jobs.First(j => !j.IsCurrent);
        u.Traits.Job!.Kind.Should().Be(current.Kind);
        u.Traits.Job.Level.Should().Be(current.Level, "the save keeps the current profession's level twice");
        Unit other = d.Campaign.Units.First(x => x.InParty && x.Uid != u.Uid && x.Traits.Jobs.Count > 0);

        current.Level = UnitJob.MaxLevel;
        past.Level = 3;
        u.Traits.Job.Xp = 99;
        FluentActions.Invoking(() => past.Level = 0).Should().Throw<ArgumentOutOfRangeException>();
        SaveDocument back = Fixtures.RoundTrip(d);

        Unit after = Find(back, u.Uid);
        after.Traits.Jobs.Select(j => (j.Kind, j.Level)).Should().Equal(u.Traits.Jobs.Select(j => (j.Kind, j.Level)));
        (after.Traits.Job!.Kind, after.Traits.Job.Level, after.Traits.Job.Xp).Should().Be((current.Kind, UnitJob.MaxLevel, 99));
        Find(back, other.Uid).Traits.Jobs.Select(j => (j.Kind, j.Level)).Should().Equal(other.Traits.Jobs.Select(j => (j.Kind, j.Level)));
    }

    [Fact]
    public void Jobs_ChangingKeepsEveryLevel_AndOnlyTheNewOneIsATrait()
    {
        SaveDocument d = Open();
        Unit u = d.Campaign.Units.First(x => x.InParty && x.Traits.Jobs.Count >= 2);
        UnitJob old = u.Traits.Jobs.Single(j => j.IsCurrent);
        UnitJob past = u.Traits.Jobs.First(j => !j.IsCurrent);
        string fresh = TestGame.Data.Traits.First(t => t.IsJob && u.Traits.Jobs.All(j => j.Kind != t.Id)).Id;

        u.Traits.SetJob(past.Kind);
        SaveDocument back = Fixtures.RoundTrip(d);

        Unit after = Find(back, u.Uid);
        (after.Traits.Job!.Kind, after.Traits.Job.Level).Should().Be((past.Kind, past.Level), "a profession met before comes back at its level");
        after.Traits.Should().NotContain(t => t.Kind == old.Kind, "only the current profession is a trait");
        after.Traits.Jobs.Single(j => j.Kind == old.Kind).Level.Should().Be(old.Level);

        after.Traits.SetJob(fresh);
        Unit again = Find(Fixtures.RoundTrip(back), u.Uid);
        (again.Traits.Job!.Kind, again.Traits.Job.Level).Should().Be((fresh, 1));
        again.Traits.Jobs.Select(j => j.Kind).Should().Contain([old.Kind, past.Kind, fresh]);
        FluentActions.Invoking(() => again.Traits.SetJob("Strong")).Should().Throw<ArgumentException>();
        again.Traits.WhyNotAdd(TestGame.Data.FindTrait(fresh)!).Should().NotBeNull("a profession is not added as a trait");
    }

    [Fact]
    public void Jobs_AFighterWithoutOne_GetsOne()
    {
        SaveDocument d = Fixtures.Open(Fixtures.Cavalier);
        Unit u = d.Campaign.Units.First(x => x.InParty && x.Traits.CanHaveJobs && x.Traits.Job is null && x.Skills is not null);
        int traits = u.Traits.Count;

        u.Traits.SetJob("Blacksmith");
        Unit after = Find(Fixtures.RoundTrip(d), u.Uid);

        (after.Traits.Job!.Kind, after.Traits.Job.Level).Should().Be(("Blacksmith", 1));
        after.Traits.Jobs.Select(j => (j.Kind, j.Level)).Should().Equal(("Blacksmith", 1));
        after.Traits.Should().HaveCount(traits + 1);
    }

    /// <summary>The save used to be refused whatever was edited: "object count is not what the edits imply".</summary>
    [Fact]
    public void Jobs_OneThatIsNotAmongTheTraits_StaysUntilAnotherIsGiven()
    {
        SaveDocument d = Fixtures.Open(Fixtures.TwoPlayers2024);
        Unit u = d.Campaign.Units.Single(x => x.InParty && x.Traits.Job is null && x.Traits.Jobs.Count > 0);
        d.HasChanges.Should().BeFalse();

        u.Level--;
        SaveDocument back = Fixtures.RoundTrip(d);

        SaveGraph after = new(Fixtures.Walk(back.File));
        after.Follow(after[u.Uid], "job")!.Get<string>("kind").Should().Be("Alchemist");
        Find(back, u.Uid).Level.Should().Be(u.Level);

        Find(back, u.Uid).Traits.SetJob("Blacksmith");
        Unit changed = Find(Fixtures.RoundTrip(back), u.Uid);
        changed.Traits.Job!.Kind.Should().Be("Blacksmith");
        changed.Traits.Jobs.Select(j => (j.Kind, j.Level)).Should().Contain(("Alchemist", 5), "the unit keeps its level in each profession");
    }

    /// <summary>The first trait of this fighter names another unit as its owner and holds the only full copy of it: a new trait must not repeat that.</summary>
    [Fact]
    public void Traits_CanBeAdded_WhenTheFirstOneHoldsItsOwnerInFull()
    {
        SaveDocument d = Fixtures.Open(Fixtures.TwoPlayers2024);
        Unit u = d.Campaign.Units.Single(x => x.InParty && x.Traits.Job is null && x.Traits.Jobs.Count > 0);
        u.Traits.Add("Brave");

        Find(Fixtures.RoundTrip(d), u.Uid).Traits.Select(t => t.Kind).Should().Equal(u.Traits.Select(t => t.Kind));
    }

    [Fact]
    public void Salary_RoundTrips_AndStaysInRange()
    {
        SaveDocument d = Open();
        Unit u = d.Campaign.Units.First(x => x.InParty);
        u.Salary.Should().BeInRange(14, 19, "a new recruit is hired at 14 to 19");

        u.Salary = 2;
        u.Level = 15;
        u.PaidSalary.Should().Be(58, "the game showed 58 for a fighter hired at 2, at level 15, on the easiest difficulty");
        TestGame.Data.FindTrait("Volunteer")!.Vars!["value"].Should().Be(10, "Volunteer takes 10% off");
        UnitRules.PaidSalary(1, 15, 0, percentOff: 10).Should().Be(52, "the game showed 52 for a Volunteer hired at 1, at level 15");
        u.Salary = 0;
        u.PaidSalary.Should().Be(0, "the game shows no wage for a fighter hired at 0");
        u.Salary = 3;
        Find(Fixtures.RoundTrip(d), u.Uid).Salary.Should().Be(3);
        FluentActions.Invoking(() => u.Salary = -1).Should().Throw<ArgumentOutOfRangeException>();
    }

    private static SaveDocument Open() => Fixtures.Open(Fixtures.ThreePlayers);

    private static Unit WithTraits(SaveDocument d) => d.Campaign.Units.First(u => u.InParty && u.Traits.Count >= 3);

    private static Unit Find(SaveDocument d, int uid) => d.Campaign.Units.First(u => u.Uid == uid);

    /// <summary>Auren's relationship holds most of the party, so an edit of its trait list must not undo theirs.</summary>
    [Fact]
    public void TraitsOfSeveralUnits_OneHoldingTheOthers_AreAllSaved()
    {
        SaveDocument doc = new(Fixtures.Read(Fixtures.ThreePlayers), new ObjectWalker(), TestGame.Data);
        Unit[] party = [.. doc.Campaign.Units.Where(u => u.InParty && u.Traits.WhyNotAdd(TestGame.Data.FindTrait("Strong")!) is null)];
        party.Length.Should().BeGreaterThan(5);
        foreach (Unit unit in party)
        {
            unit.Traits.Add("Strong");
            unit.Level = 9;
        }

        SaveDocument after = new(doc.Build(), new ObjectWalker(), TestGame.Data);

        after.Campaign.Units.Where(u => party.Any(p => p.Uid == u.Uid)).Should().OnlyContain(u => u.Level == 9 && u.Traits.Any(t => t.Kind == "Strong"));
    }

    private static IEnumerable<(string, int, int)> Values(Unit unit) => unit.Traits.Select(t => (t.Kind, t.Level, t.Xp));
}
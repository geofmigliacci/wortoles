using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;
using Wortoles.Format.Container;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class AddFighterTests
{
    [Theory]
    [InlineData(Fixtures.ThreePlayers)]
    [InlineData(Fixtures.Cavalier)]
    [InlineData(Fixtures.Lycanthrope)]
    public void EveryRecruit_CanBeAddedAndReadsBack(string name)
    {
        SaveDocument doc = Fixtures.Open(name);
        int before = doc.Campaign.Units.Count(u => u.InParty);
        List<Unit> added = [.. doc.Catalog.Recruits.Select((c, i) => doc.Campaign.AddFighter(c, null, i % 2 == 1))];
        added.Select(u => u.Kind).Should().Equal(doc.Catalog.Recruits.Select(c => c.Id));

        doc.HasChanges.Should().BeTrue();
        SaveDocument back = Fixtures.RoundTrip(doc);

        back.HasChanges.Should().BeFalse();
        back.Campaign.Units.Count(u => u.InParty).Should().Be(before + added.Count);
        foreach (Unit unit in added)
        {
            Unit read = back.Campaign.Units.Single(u => u.Uid == unit.Uid);
            read.Should().BeEquivalentTo(
                new { unit.Name, unit.Kind, unit.Level, unit.UsedUpgrades, unit.LearntSkills, unit.Salary, unit.Stored, InParty = true });
            read.Traits.CanHaveJobs.Should().Be(unit.Traits.CanHaveJobs);
            read.Traits.Select(t => t.Kind).Should().Equal(unit.Traits.Select(t => t.Kind));
        }
    }

    [Theory]
    [InlineData(Fixtures.ThreePlayers)]
    [InlineData(Fixtures.Cavalier)]
    [InlineData(Fixtures.Lycanthrope)]
    public void NewFighter_IsNamedWhereverThePartyIs(string name)
    {
        SaveDocument doc = Fixtures.Open(name);
        int old = doc.Campaign.Units.First(u => u.InParty).Uid;
        int added = Add(doc, "Wolf").Uid;

        WalkResult walk = Fixtures.Walk(doc.Build());

        Lists(walk, added).Should().BeEquivalentTo("ent.Player.allUnits", "ent.Player.uiPrefs", "st.GameState.persistStates", "st.player.Camp.entries");
        Lists(walk, added).Should().BeSubsetOf(Lists(walk, old));
    }

    [Fact]
    public void NewFighter_CanBeEditedBeforeTheFirstSave()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        Unit unit = Add(doc, "Swordman");
        unit.Level = 7;
        unit.Xp = 12;
        unit.AptitudePoints = 3;
        unit.Salary = 20;
        unit.SetUpgrades([new UnitUpgrade("Strength", false, 4)]);
        unit.Traits.Add("Strong");
        unit.Traits.SetJob("Blacksmith");
        unit.Skills!.Toggle("BraveDuel");

        Unit read = Fixtures.RoundTrip(doc).Campaign.Units.Single(u => u.Uid == unit.Uid);

        read.Should().BeEquivalentTo(new { Level = 7, Xp = 12, AptitudePoints = 3, Salary = 20, unit.Upgrades, unit.LearntSkills, UsedUpgrades = 1 });
        read.Traits.Select(t => t.Kind).Should().Equal("Strong", "Blacksmith");
        read.Traits.Job!.Kind.Should().Be("Blacksmith");
    }

    [Fact]
    public void NewFighter_StartsAsTheGamesOwnDo()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.Cavalier);
        Unit sword = Add(doc, "Swordman");
        Unit bear = Add(doc, "Bear");
        SaveGraph graph = new(Fixtures.Walk(doc.Build()));

        ObjectRecord starter = graph.OfClass("st.Unit").First(u => u.Get<string>("name") == "Pelry"); // a Swordsman of a new game
        string?[] gear = ["weapon", "left", "armor"];
        gear.Select(f => graph.Follow(graph[sword.Uid], f!)?.Get<string>("kind")).Should().Equal(gear.Select(f => graph.Follow(starter, f!)?.Get<string>("kind")));
        sword.LearntSkills.Should().Equal("Taunt");
        bear.Traits.Select(t => t.Kind).Should().Equal("GreatVitality");
        bear.LearntSkills.Should().BeEmpty();
    }

    /// <summary>The game describes the werewolf class only in a save that has held a lycanthrope, so most new games do not have it.</summary>
    [Fact]
    public void NewFighter_CanBeAdded_WhenTheSaveNeverHeldALycanthrope()
    {
        SaveDocument cured = Fixtures.Open(Fixtures.Lycanthrope);
        cured.Campaign.Units.Single(u => u.Lycanthropy.Form is not null).Lycanthropy.SetForm(null);
        SaveFile file = cured.Build();
        file.Body[file.Body.AsSpan().IndexOf("st.unit.UnitClassDataWerewolf"u8)] = (byte)'x'; // no object of that class is left
        SaveDocument doc = Fixtures.Load(file);
        doc.Campaign.WhyNotChangeParty.Should().BeNull();

        Unit unit = Add(doc, "Swordman");

        unit.Lycanthropy.Forms.Should().BeEmpty();
        Fixtures.RoundTrip(doc).Campaign.Units.Should().ContainSingle(u => u.Uid == unit.Uid).Which.Kind.Should().Be("Swordman");
    }

    [Fact]
    public void AddedFighters_AndEditsOfTheOthers_GoInOneSave()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        foreach (Unit unit in doc.Campaign.Units.Where(u => u.InParty))
        {
            unit.Level = 9;
            unit.Salary += 1;
        }

        Add(doc, "Pony");
        Add(doc, "WarHorse");
        SaveDocument back = Fixtures.RoundTrip(doc);
        Add(back, "Hunter"); // and again on the save that holds the first two

        Fixtures.RoundTrip(back).Campaign.Units.Where(u => u.InParty).TakeLast(3).Select(u => u.Kind).Should().Equal("Pony", "WarHorse", "Hunter");
    }

    /// <summary>
    /// A character who left the party can stay in the order shown in game. It is then no longer in <c>allUnits</c>, so the save writes it in full in
    /// that list. The fixture's pony, last in both lists, is moved there.
    /// </summary>
    [Theory, InlineData(false), InlineData(true)]
    public void NewFighter_CanBeAdded_WhenTheOrderHoldsSomeoneWhoLeft(bool leftIsFirst)
    {
        SaveFile file = Fixtures.Read(Fixtures.Cavalier);
        SaveGraph graph = new(Fixtures.Walk(file));
        ObjectRecord host = graph.OfClass("ent.Player").First();
        FieldSpan units = host.Field("allUnits")!;
        FieldSpan prefs = host.Field("uiPrefs")!;
        List<ObjectRecord> party = graph.FollowAll(host, "allUnits");
        ObjectRecord pony = party[^1];
        byte[] record = file.Body[pony.Begin..pony.End];
        byte[][] others = [.. party.SkipLast(1).Select(u => EditPlan.WInt(u.Uid))];
        EditPlan plan = new();
        plan.Add(new Splice(units.Start, 1, EditPlan.WInt(party.Count))); // one fewer, as a count + 1
        plan.Add(new Splice(pony.Begin, record.Length, []));
        plan.Set(prefs, [4, 1, .. EditPlan.WList(leftIsFirst ? [record, .. others] : [.. others, record])]); // mapGoals is empty
        file.Body = plan.Apply(file.Body);
        SaveDocument doc = Fixtures.Load(file);
        doc.Campaign.WhyNotChangeParty.Should().BeNull();

        Add(doc, "Bear");
        Add(doc, "Hunter");
        SaveGraph back = new(Fixtures.Walk(Fixtures.RoundTrip(doc).File));

        ObjectRecord saved = back.OfClass("ent.Player").First();
        List<object?> order = (List<object?>)saved.Get<Dictionary<string, object?>>("uiPrefs")!["orderedUnits"]!;
        order.Should().HaveCount(party.Count + 2);
        order.OfType<Ref>().TakeLast(2).Select(r => back[r.Uid].Get<string>("name")).Should().Equal("Bear", "Hunter");
        back.FollowAll(saved, "allUnits").Select(u => u.Uid).Should().NotContain(pony.Uid).And.HaveCount(party.Count + 1);
    }

    [Fact]
    public void Recruits_LeaveOutBossesFoesAndStoryAnimals()
    {
        string[] ids = [.. TestGame.Data.Recruits.Select(c => c.Id)];

        ids.Should().Contain(["Swordman", "Thaumaturge", "Hunter", "Duellist", "Bear", "BearFierce", "WolfFierce", "Pony", "WarHorse", "WarHorseHeavy"]);
        ids.Should().NotContain(["Civil", "Merchant", "Werewolf", "GhostWolf", "Pig", "TrackerBears", "PlaguedRat", "PitRat", "FoeWarHorseLight", "GwennaHorse", "SettingWarHorse", "Hussard", "Cart", "Kaghal"]);
        ids.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void AddFighter_RefusesWhatCannotJoin()
    {
        Campaign campaign = Fixtures.Open(Fixtures.Cavalier).Campaign;
        UnitClass bear = TestGame.Data.FindClass("Bear")!;
        Action boss = () => campaign.AddFighter(TestGame.Data.FindClass("Werewolf")!, "Wolfy", false);
        Action noName = () => campaign.AddFighter(bear, "  ", false);
        Action longName = () => campaign.AddFighter(bear, "Ferocious Bear", false);

        boss.Should().Throw<ArgumentException>();
        noName.Should().Throw<ArgumentException>();
        longName.Should().Throw<ArgumentException>();
        campaign.AddFighter(TestGame.Data.FindClass("BearFierce")!, null, false).Name.Should().Be("Ferocious Bear", "a class's own name can be longer");
    }

    private static Unit Add(SaveDocument doc, string kind) => doc.Campaign.AddFighter(doc.Catalog.FindClass(kind)!, null, false);

    /// <summary>The fields outside any unit or class data that name the unit, its own record included.</summary>
    private static HashSet<string> Lists(WalkResult walk, int uid)
    {
        ObjectRecord unit = walk.Objects.Single(o => o.Uid == uid);
        return [.. walk.BackRefs.Where(b => b.Uid == uid).Select(b => b.At).Append(unit.Begin)
            .Select(at => (At: at, In: walk.Objects.Where(o => o != unit && o.Begin <= at && at < o.End).MinBy(o => o.End - o.Begin)!))
            .Select(m => $"{m.In.Class}.{m.In.Fields!.First(f => f.Value.Range.Contains(m.At)).Key}")
            .Where(f => f.StartsWith("ent.Player.", StringComparison.Ordinal) || f.StartsWith("st.GameState.", StringComparison.Ordinal) || f.StartsWith("st.player.Camp.", StringComparison.Ordinal))];
    }
}
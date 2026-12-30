using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class RemoveFighterTests
{
    [Theory, MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Relinking_WithoutEdits_ChangesNothing(string name)
    {
        byte[] body = Fixtures.Read(name).Body;

        Relinker.Apply(body, Fixtures.Walk(Fixtures.Read(name)), new EditPlan()).Should().Equal(body);
    }

    /// <summary>Each member in turn, the first included: it holds the only full copy of much that the rest of the save uses.</summary>
    [Theory]
    [InlineData(Fixtures.ThreePlayers)]
    [InlineData(Fixtures.Cavalier)]
    [InlineData(Fixtures.Lycanthrope)]
    public void EachFighter_CanLeave_AndEverythingElseStaysAsItWas(string name)
    {
        SaveGraph before = new(Fixtures.Walk(Fixtures.Read(name)));
        foreach (int uid in Fixtures.Open(name).Campaign.Units.Where(u => u.InParty).Select(u => u.Uid))
        {
            SaveDocument doc = Fixtures.Open(name);
            Unit unit = doc.Campaign.Units.Single(u => u.Uid == uid);
            if (doc.Campaign.WhyNotRemove(unit) is not null)
            {
                continue; // a horse someone rides
            }

            doc.Campaign.RemoveFighter(unit);
            doc.HasChanges.Should().BeTrue();
            SaveDocument back = Fixtures.RoundTrip(doc);

            back.HasChanges.Should().BeFalse();
            SaveGraph after = new(Fixtures.Walk(back.File));
            string[] lists = ["allUnits", "persistStates", "entries", "uiPrefs", "goals"];
            foreach (ObjectRecord old in before.Walk.Objects.Where(o => after.Contains(o.Uid)))
            {
                ObjectRecord now = after[old.Uid];
                now.Class.Should().Be(old.Class);
                foreach ((string field, FieldSpan value) in old.Fields!.Where(f => !lists.Contains(f.Key)))
                {
                    Same(value.Value, now.Field(field)!.Value).Should().BeTrue($"{old.Class}.{field} of {old.Uid} must not change");
                }
            }

            Members(after).Should().Equal(Members(before).Where(u => u != uid));
            back.Campaign.Units.Where(u => u.InParty).Select(u => u.Uid).Should().NotContain(uid);
            CampAndOrder(after).Should().Equal(CampAndOrder(before).Where(u => u != uid));
        }
    }

    [Fact]
    public void AddedAndRemovedFighters_WithOtherEdits_GoInOneSave()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        Unit[] party = [.. doc.Campaign.Units.Where(u => u.InParty)];
        Unit bear = doc.Campaign.AddFighter(TestGame.Data.FindClass("Bear")!, "Bear", false);
        Unit undone = doc.Campaign.AddFighter(TestGame.Data.FindClass("Wolf")!, "Wolf", false);
        party[0].Level = 3;
        party[2].Level = 11;
        doc.Campaign.RemoveFighter(party[0]);
        doc.Campaign.RemoveFighter(party[1]);
        doc.Campaign.RemoveFighter(undone);

        SaveDocument back = Fixtures.RoundTrip(doc);

        back.Campaign.Units.Where(u => u.InParty).Select(u => u.Uid).Should().Equal([.. party.Skip(2).Select(u => u.Uid), bear.Uid]);
        back.Campaign.Units.Single(u => u.Uid == party[2].Uid).Level.Should().Be(11);
    }

    [Fact]
    public void AddingThenRemoving_LeavesTheSaveAsItWas()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.Cavalier);

        doc.Campaign.RemoveFighter(doc.Campaign.AddFighter(TestGame.Data.FindClass("Bear")!, "Bear", false));

        doc.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void ASaveWhosePartyCannotChange_RefusesBoth_AndSoDoesSomeoneOutsideTheParty()
    {
        Campaign campaign = Fixtures.Open(Fixtures.ThreePlayers).Campaign;
        Unit member = campaign.Units.First(u => u.InParty);
        Unit gone = campaign.AddFighter(TestGame.Data.FindClass("Bear")!, "Bear", false);
        campaign.RemoveFighter(gone);
        campaign.WhyNotRemove(gone).Should().Contain("not in the party");

        campaign.WhyNotChangeParty = "Too old.";

        campaign.WhyNotRemove(member).Should().Be("Too old.");
        campaign.Invoking(c => c.RemoveFighter(member)).Should().Throw<NotSupportedException>().WithMessage("Too old.");
        campaign.Invoking(c => c.AddFighter(TestGame.Data.FindClass("Bear")!, "Bear", false)).Should().Throw<NotSupportedException>().WithMessage("Too old.");
        campaign.Units.Should().Contain(member);
    }

    [Fact]
    public void ARiddenHorse_AndTheLastPerson_Stay()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.Cavalier);
        Unit rider = doc.Campaign.Units.First(u => u.Cavalier is not null && u.InParty);
        Unit horse = doc.Campaign.Units.Single(u => u.InParty && u.Kind == "WarHorse");
        doc.Campaign.WhyNotRemove(horse).Should().Contain("rides");

        Unit[] people = [.. doc.Campaign.Units.Where(u => u.InParty && u != rider && TestGame.Data.WeaponClassOf(u.UnitClass!) is not null)];
        doc.Campaign.RemoveFighter(rider);
        doc.Campaign.WhyNotRemove(horse).Should().BeNull("its rider left");
        foreach (Unit person in people.SkipLast(1))
        {
            doc.Campaign.RemoveFighter(person);
        }

        Action last = () => doc.Campaign.RemoveFighter(people[^1]);
        last.Should().Throw<NotSupportedException>().WithMessage("*at least one fighter*");
        Fixtures.RoundTrip(doc).Campaign.Units.Count(u => u.InParty).Should().Be(doc.Campaign.Units.Count(u => u.InParty));
    }

    private static IEnumerable<int> Members(SaveGraph graph) => graph.FollowAll(graph.OfClass("ent.Player").First(), "allUnits").Select(u => u.Uid);

    private static IEnumerable<int> CampAndOrder(SaveGraph graph)
    {
        List<object?> order = (List<object?>)graph.OfClass("ent.Player").First().Get<Dictionary<string, object?>>("uiPrefs")!["orderedUnits"]!;
        FieldSpan camp = graph.OfClass("st.player.Camp").First().Field("entries")!;
        return order.OfType<Ref>().Select(r => r.Uid)
            .Concat(graph.Walk.BackRefs.Where(b => camp.Range.Contains(b.At) && graph[b.Uid].Class == "st.Unit").Select(b => b.Uid));
    }

    /// <summary>Compares decoded values; a reference by the uid it names, wherever the object is written.</summary>
    private static bool Same(object? a, object? b) => (a, b) switch
    {
        (List<object?> x, List<object?> y) => x.Count == y.Count && x.Zip(y).All(p => Same(p.First, p.Second)),
        (List<MapEntry> x, List<MapEntry> y) => x.Count == y.Count && x.Zip(y).All(p => Same(p.First.Key, p.Second.Key) && Same(p.First.Value, p.Second.Value)),
        (Dictionary<string, object?> x, Dictionary<string, object?> y) => x.Count == y.Count && x.All(p => Same(p.Value, y[p.Key])),
        (byte[] x, byte[] y) => x.AsSpan().SequenceEqual(y),
        _ => Equals(a, b),
    };
}
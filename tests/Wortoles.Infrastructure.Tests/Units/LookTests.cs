using Wortoles.Domain.Units;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class LookTests
{
    [Theory, MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void EveryFighter_CanGetAnotherLook_AndItsOwnBack(string name)
    {
        SaveDocument doc = Fixtures.Open(name);
        doc.HasChanges.Should().BeFalse();
        Unit[] fighters = [.. doc.Campaign.Units.Where(u => u.InParty && u.LycanthropeForms.Count > 0)];
        fighters.Should().NotBeEmpty().And.OnlyContain(u => u.Look != null);
        doc.Campaign.Units.Where(u => u.InParty).Except(fighters).Should().OnlyContain(u => u.Look == null, "the rest are animals");
        Look[] old = [.. fighters.Select(f => f.Look!)];
        foreach (Unit fighter in fighters)
        {
            Look other = fighter.Look!.WithWoman(!fighter.Look.Woman).WithFace(11);
            fighter.Look = other with { Hair = other.Hairs[^1], Tattoo = 4, WarPaint = 35, HairColor = other.HairColors[^1], TattooColor = Look.MarkColors[2] };
        }

        SaveDocument back = Fixtures.RoundTrip(doc);

        back.HasChanges.Should().BeFalse();
        Unit[] read = [.. fighters.Select(f => back.Campaign.Units.Single(u => u.Uid == f.Uid))];
        read.Select(u => u.Look).Should().Equal(fighters.Select(f => f.Look));
        OtherFields(back, read[0]).Should().Equal(OtherFields(doc, fighters[0]));
        for (int i = 0; i < read.Length; i++)
        {
            read[i].Look = old[i];
        }

        back.Build().Body.Should().Equal(doc.File.Body, "the save is then what the game wrote");
    }

    [Theory, InlineData(false), InlineData(true)]
    public void NewFighter_HasALookToEdit(bool woman)
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        Unit fighter = doc.Campaign.AddFighter(doc.Catalog.FindClass("Swordman")!, "New", woman);
        fighter.Look!.Woman.Should().Be(woman);
        fighter.Look = fighter.Look.WithWoman(!woman) with { WarPaint = 7 };

        SaveDocument back = Fixtures.RoundTrip(doc);

        back.Campaign.Units.Single(u => u.Uid == fighter.Uid).Look.Should().Be(fighter.Look);
        doc.Campaign.AddFighter(doc.Catalog.FindClass("Bear")!, "Bear", woman).Should().Match<Unit>(b => b.Look == null && b.HorseLook == null);
    }

    [Fact]
    public void Look_RefusesWhatTheGameDoesNotOffer()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.Cavalier);
        Unit fighter = doc.Campaign.Units.First(u => u.InParty && u.Look is not null);
        Unit animal = doc.Campaign.Units.First(u => u.InParty && u.Look is null);

        fighter.Invoking(f => f.Look = f.Look! with { Face = 40 }).Should().Throw<ArgumentException>();
        animal.Invoking(a => a.Look = fighter.Look).Should().Throw<NotSupportedException>();
    }

    /// <summary>What <c>skinData</c> holds besides the look.</summary>
    private static Dictionary<string, object?> OtherFields(SaveDocument doc, Unit unit)
    {
        ObjectRecord record = Fixtures.Walk(doc.File).Objects.Single(o => o.Uid == unit.Uid);
        string[] edited = ["face", "skinPalette", "hair", "beard", "tattoo", "warpaint", "skinColor", "hairColor", "tattooColor", "warpaintColor"];
        return record.Get<Dictionary<string, object?>>("skinData")!.Where(e => !edited.Contains(e.Key)).ToDictionary();
    }
}
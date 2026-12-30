using Wortoles.Domain.Units;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

public class HorseLookTests
{
    [Theory]
    [InlineData(Fixtures.ThreePlayers)]
    [InlineData(Fixtures.Cavalier)]
    [InlineData(Fixtures.Lycanthrope)]
    public void EveryHorse_CanGetAnotherCoat_AndItsOwnBack(string name)
    {
        SaveDocument doc = Fixtures.Open(name);
        Unit[] horses = [.. doc.Campaign.Units.Where(u => u.InParty && (u.ClassId == "Pony" || u.IsMount))];
        horses.Should().NotBeEmpty().And.OnlyContain(u => u.HorseLook != null && u.HorseLook.IsPony == (u.ClassId == "Pony"));
        doc.Campaign.Units.Except(horses).Where(u => u.InParty).Should().OnlyContain(u => u.HorseLook == null);
        HorseLook[] old = [.. horses.Select(h => h.HorseLook!)];
        foreach (Unit horse in horses)
        {
            horse.HorseLook = horse.HorseLook!.IsPony ? new(true, 11) : new(false, 13, 7, 9, 0, 8);
        }

        SaveDocument back = Fixtures.RoundTrip(doc);

        back.HasChanges.Should().BeFalse();
        Unit[] read = [.. horses.Select(h => back.Campaign.Units.Single(u => u.Uid == h.Uid))];
        read.Select(u => u.HorseLook).Should().Equal(horses.Select(h => h.HorseLook));
        for (int i = 0; i < read.Length; i++)
        {
            read[i].HorseLook = old[i];
        }

        SaveDocument again = Fixtures.RoundTrip(back);
        horses.Select(h => again.Campaign.Units.Single(u => u.Uid == h.Uid).HorseLook).Should().Equal(old);
    }

    [Fact]
    public void NewHorses_HaveACoatToEdit()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.Cavalier);
        Unit pony = doc.Campaign.AddFighter(doc.Catalog.FindClass("Pony")!, "Pony", woman: false);
        Unit warHorse = doc.Campaign.AddFighter(doc.Catalog.FindClass("WarHorse")!, "Horse", woman: false);
        pony.HorseLook = pony.HorseLook! with { Coat = 7 };
        warHorse.HorseLook = new(false, 5, 0, 0, 3, 1);

        SaveDocument back = Fixtures.RoundTrip(doc);

        back.Campaign.Units.Single(u => u.Uid == pony.Uid).HorseLook.Should().Be(pony.HorseLook);
        back.Campaign.Units.Single(u => u.Uid == warHorse.Uid).HorseLook.Should().Be(warHorse.HorseLook);
        pony.Invoking(p => p.HorseLook = warHorse.HorseLook).Should().Throw<NotSupportedException>("a pony has pictures of its own");
        pony.Invoking(p => p.HorseLook = new(true, 12)).Should().Throw<ArgumentException>();
    }
}
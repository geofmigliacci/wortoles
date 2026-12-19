using Wortoles.Domain.Units;
using Wortoles.Format.Container;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Units;

/// <summary>A lycanthrope is its trait, a gene in its status and the class it turns into, as the game wrote them for Thierthert.</summary>
public class LycanthropyTests
{
    [Fact]
    public void Read_FindsTheLycanthropeOfTheSave()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));

        doc.Campaign.Units.Where(u => u.LycanthropeForm is not null).Should().ContainSingle().Which.Name.Should().Be("Thierthert");
        doc.HasChanges.Should().BeFalse();
        doc.Campaign.Units.Where(u => !u.InParty).Should().OnlyContain(u => u.LycanthropeForms.Count == 0);
    }

    [Fact]
    public void CuredThenInfectedAgain_HoldsWhatTheGameWrote()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        string game = Records(doc.File, "Thierthert");
        Wolf(doc).SetLycanthropeForm(null);
        Wolf(doc).Traits.Should().NotContain(t => t.Kind == "Werewolf");

        SaveDocument cured = Open(doc.Build());
        Wolf(cured).LycanthropeForm.Should().BeNull();
        Records(cured.File, "Thierthert").Should().Be("[] -> ");
        Wolf(cured).SetLycanthropeForm("Werewolf");
        SaveDocument again = Open(cured.Build());

        Records(again.File, "Thierthert").Should().Be(game);
        Wolf(again).Traits.Should().ContainSingle(t => t.Kind == "Werewolf");
    }

    [Theory]
    [InlineData("Werewolf", "WerewolfGeneGamma 1 0 1] -> Werewolf")]
    [InlineData("WerewolfBear", "WerewolfGeneBeta 1 0 1] -> WerewolfBear")]
    public void EveryFighterOfEverySave_CanBeInfected(string form, string expected)
    {
        foreach (string fixture in new[] { Fixtures.ThreePlayers, Fixtures.Cavalier, Fixtures.Lycanthrope })
        {
            SaveDocument doc = Open(Fixtures.Read(fixture));
            List<Unit> fighters = [.. doc.Campaign.Units.Where(u => u.LycanthropeForms.Count > 0)];
            fighters.Should().NotBeEmpty();
            fighters.ForEach(f => f.SetLycanthropeForm(form));

            SaveDocument after = Open(doc.Build());

            fighters.Should().OnlyContain(f => Records(after.File, f.Name!).EndsWith(expected, StringComparison.Ordinal));
            if (fixture == Fixtures.ThreePlayers)
            {
                Records(after.File, "Romral").Should().StartWith("[Ratkiller ", "the other statuses stay");
            }

            after.Campaign.Units.Where(u => u.LycanthropeForm == form).Should().HaveCount(fighters.Count);
        }
    }

    [Fact]
    public void NewFighter_CanBeALycanthrope_AndAnAnimalCannot()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Cavalier));
        Unit fighter = doc.Campaign.AddFighter(doc.Catalog.FindClass("Swordman")!, "Wolf", false);
        Unit bear = doc.Campaign.AddFighter(doc.Catalog.FindClass("Bear")!, "Bear", false);
        fighter.SetLycanthropeForm("WerewolfBear");

        bear.Invoking(b => b.SetLycanthropeForm("Werewolf")).Should().Throw<NotSupportedException>();
        Records(Open(doc.Build()).File, "Wolf").Should().Be("[WerewolfGeneBeta 1 0 1] -> WerewolfBear");
    }

    [Fact]
    public void TheTrait_ComesAndGoesWithTheLycanthropy()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        Unit wolf = Wolf(doc);

        wolf.RemoveTrait(wolf.Traits.Single(t => t.Kind == "Werewolf"));
        wolf.LycanthropeForm.Should().BeNull();
        wolf.Invoking(w => w.AddTrait("Werewolf")).Should().Throw<NotSupportedException>().WithMessage("Lycanthropy is chosen*");
        wolf.Invoking(w => w.SetLycanthropeForm("Bear")).Should().Throw<ArgumentException>();
    }

    private static SaveDocument Open(SaveFile file) => new(file, new ObjectWalker(), TestGame.Data);

    private static Unit Wolf(SaveDocument doc) => doc.Campaign.Units.Single(u => u.InParty && u.Name == "Thierthert");

    /// <summary>The status and the form of a party member, read straight from the save.</summary>
    private static string Records(SaveFile file, string name)
    {
        SaveGraph graph = new(new ObjectWalker().Walk(file.Body, new HashSet<string> { "*" }));
        ObjectRecord unit = graph.FollowAll(graph.OfClass(SaveClasses.Player).First(), "allUnits").First(u => u.Get<string>("name") == name);
        ObjectRecord data = unit.Get<List<MapEntry>>("systemData")!.Select(e => graph.Follow(e.Value)).First(d => d?.Class == SaveClasses.UnitClassesData)!;
        IEnumerable<string> status = graph.FollowAll(unit, "status")
            .Select(s => $"{s.Get<string>("kind")} {s.Get<int>("count")} {s.Get<int>("tempCount")} {s.Get<int>("cancelCount")}");
        return $"[{string.Join(", ", status)}] -> {graph.Follow(data, "werewolf")?.Get<string>("kind")}";
    }
}
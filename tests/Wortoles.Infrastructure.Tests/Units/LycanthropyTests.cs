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

        doc.Campaign.Units.Where(u => u.Lycanthropy.Form is not null).Should().ContainSingle().Which.Name.Should().Be("Thierthert");
        doc.HasChanges.Should().BeFalse();
        doc.Campaign.Units.Where(u => !u.InParty).Should().OnlyContain(u => u.Lycanthropy.Forms.Count == 0);
    }

    [Fact]
    public void CuredThenInfectedAgain_HoldsWhatTheGameWrote()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        string game = Records(doc.File, "Thierthert");
        Wolf(doc).Lycanthropy.SetForm(null);
        Wolf(doc).Traits.Should().NotContain(t => t.Kind == "Werewolf");

        SaveDocument cured = Open(doc.Build());
        Wolf(cured).Lycanthropy.Form.Should().BeNull();
        Records(cured.File, "Thierthert").Should().Be("[] -> ");
        Wolf(cured).Lycanthropy.SetForm("Werewolf");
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
            List<Unit> fighters = [.. doc.Campaign.Units.Where(u => u.Lycanthropy.Forms.Count > 0)];
            fighters.Should().NotBeEmpty();
            fighters.ForEach(f => f.Lycanthropy.SetForm(form));

            SaveDocument after = Open(doc.Build());

            fighters.Should().OnlyContain(f => Records(after.File, f.Name!).EndsWith(expected, StringComparison.Ordinal));
            if (fixture == Fixtures.ThreePlayers)
            {
                Records(after.File, "Romral").Should().StartWith("[Ratkiller ", "the other statuses stay");
            }

            after.Campaign.Units.Where(u => u.Lycanthropy.Form == form).Should().HaveCount(fighters.Count);
        }
    }

    [Fact]
    public void NewFighter_CanBeALycanthrope_AndAnAnimalCannot()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Cavalier));
        Unit fighter = doc.Campaign.AddFighter(doc.Catalog.FindClass("Swordman")!, "Wolf", false);
        Unit bear = doc.Campaign.AddFighter(doc.Catalog.FindClass("Bear")!, "Bear", false);
        fighter.Lycanthropy.SetForm("WerewolfBear");

        bear.Invoking(b => b.Lycanthropy.SetForm("Werewolf")).Should().Throw<NotSupportedException>();
        Records(Open(doc.Build()).File, "Wolf").Should().Be("[WerewolfGeneBeta 1 0 1] -> WerewolfBear");
    }

    [Fact]
    public void TheTrait_ComesAndGoesWithTheLycanthropy()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        Unit wolf = Wolf(doc);

        wolf.Traits.Remove(wolf.Traits.Single(t => t.Kind == "Werewolf"));
        wolf.Lycanthropy.Form.Should().BeNull();
        wolf.Invoking(w => w.Traits.Add("Werewolf")).Should().Throw<NotSupportedException>().WithMessage("Lycanthropy is chosen*");
        wolf.Invoking(w => w.Lycanthropy.SetForm("Bear")).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Injection_IsAddedReplacedAndTakenAway()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        Wolf(doc).Lycanthropy.Injection.Should().BeNull();
        Wolf(doc).Lycanthropy.Injections.Select(i => i.Skill!.Name).Should().Equal("Pack Instinct", "Corrosive Bite", "Infectious Injection", "Metabolic Injection");
        string before = Records(doc.File, "Thierthert");

        Wolf(doc).Lycanthropy.SetInjection("WerewolfMetabolic");
        doc = Open(doc.Build());
        Records(doc.File, "Thierthert").Should().Be("[WerewolfGeneGamma 1 0 1, WerewolfMetabolic 1 0 1] -> Werewolf");
        Wolf(doc).Lycanthropy.Injection.Should().Be("WerewolfMetabolic");
        doc.HasChanges.Should().BeFalse();

        Wolf(doc).Lycanthropy.SetInjection("WerewolfInfecting");
        Wolf(doc).Lycanthropy.SetForm("WerewolfBear");
        doc = Open(doc.Build());
        Records(doc.File, "Thierthert").Should().Be("[WerewolfGeneBeta 1 0 1, WerewolfInfecting 1 0 1] -> WerewolfBear");

        Wolf(doc).Lycanthropy.SetInjection(null);
        Wolf(doc).Lycanthropy.SetForm("Werewolf");
        Records(Open(doc.Build()).File, "Thierthert").Should().Be(before);
    }

    [Fact]
    public void Injection_GoesWithTheLycanthropy()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        Wolf(doc).Lycanthropy.SetInjection("WerewolfPackInstinct");
        doc = Open(doc.Build());
        Wolf(doc).Lycanthropy.SetForm(null);

        Wolf(doc).Lycanthropy.Injection.Should().BeNull();
        Wolf(doc).Invoking(w => w.Lycanthropy.SetInjection("WerewolfPackInstinct")).Should().Throw<InvalidOperationException>();
        Records(Open(doc.Build()).File, "Thierthert").Should().Be("[] -> ");
    }

    [Fact]
    public void Injection_CanBeGivenWithTheLycanthropy_ToANewFighterToo()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.ThreePlayers));
        Unit old = doc.Campaign.Units.First(u => u.Lycanthropy.Forms.Count > 0 && u.Name != "Romral");
        Unit fighter = doc.Campaign.AddFighter(doc.Catalog.FindClass("Swordman")!, "Wolf", false);
        foreach (Unit unit in new[] { old, fighter })
        {
            unit.Lycanthropy.SetForm("Werewolf");
            unit.Lycanthropy.SetInjection("WerewolfCorrosiveBite");
            unit.Invoking(u => u.Lycanthropy.SetInjection("Werewolf")).Should().Throw<ArgumentException>();
        }

        SaveFile saved = doc.Build();

        Records(saved, old.Name!).Should().EndWith("WerewolfGeneGamma 1 0 1, WerewolfCorrosiveBite 1 0 1] -> Werewolf");
        Records(saved, "Wolf").Should().Be("[WerewolfGeneGamma 1 0 1, WerewolfCorrosiveBite 1 0 1] -> Werewolf");
    }

    [Fact]
    public void Mutations_FollowTheForm_AndGoWithTheCure()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        string[] before = [.. Wolf(doc).LearntSkills];
        Wolf(doc).Lycanthropy.Mutations.Select(m => m.SkillId).Should().HaveCount(8).And.Contain("TacticTearing").And.NotContain("HungryBite");
        Wolf(doc).Lycanthropy.SetMutation("TacticTearing", true);
        Wolf(doc).Lycanthropy.SetMutation("PackValor", true);
        Wolf(doc).Invoking(w => w.Lycanthropy.SetMutation("HungryBite", true)).Should().Throw<ArgumentException>("it is the bear's");

        doc = Open(doc.Build());
        Wolf(doc).LearntSkills.Should().Equal([.. before, "TacticTearing", "PackValor"]);
        Wolf(doc).Lycanthropy.SetForm("WerewolfBear");
        Wolf(doc).LearntSkills.Should().Equal([.. before, "PackValor"], "a bear cannot have the wolf's");
        Wolf(doc).Lycanthropy.Mutations.Select(m => m.SkillId).Should().HaveCount(8).And.Contain("HungryBite");

        doc = Open(doc.Build());
        Wolf(doc).Lycanthropy.SetForm(null);
        Wolf(Open(doc.Build())).LearntSkills.Should().Equal(before);
    }

    [Fact]
    public void Mutations_StayWhenAClassSkillIsPicked()
    {
        SaveDocument doc = Open(Fixtures.Read(Fixtures.Lycanthrope));
        Unit wolf = Wolf(doc);
        string pick = wolf.Skills!.Tiers[^1].Skills[0].Id;
        wolf.Lycanthropy.SetMutation("PackValor", true);
        wolf.Skills.Toggle(pick);
        wolf.LearntSkills.Should().Contain(["PackValor", pick]);

        wolf.Lycanthropy.SetMutation("PackValor", false);
        wolf.Skills.Toggle(pick);
        wolf.LearntSkills.Should().NotContain(["PackValor", pick]);
        doc.HasChanges.Should().BeFalse();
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
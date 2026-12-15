using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.Domain.Tests.Units;

public class UnitRulesTests
{
    [Fact]
    public void WithTotal_AdjustsTheLastPlainBonus()
    {
        List<UnitUpgrade> ups = [new("Strength", true, 2), new("Strength", false, 4), new("Movement", false, 1)];

        UnitRules.WithTotal(ups, "Strength", 5, 13).Should().Equal([new UnitUpgrade("Strength", true, 2), new UnitUpgrade("Strength", false, 6), new UnitUpgrade("Movement", false, 1)]);
        UnitRules.WithTotal(ups, "Strength", 5, 7).Should().Equal([new UnitUpgrade("Strength", true, 2), new UnitUpgrade("Movement", false, 1)]);
        UnitRules.WithTotal(ups, "Dexterity", 4, 6).Should().Equal(new("Strength", true, 2), new("Strength", false, 4), new("Movement", false, 1), new("Dexterity", false, 2));
    }

    [Fact]
    public void TraitProblem_RefusesDuplicatesAndConflicts()
    {
        Trait strong = new("Strong", "Strong", null, 0, false, ["Sickly"]);
        Dictionary<string, Trait> traits = new[] { strong, new Trait("Sickly", "Sickly", null, 0, true, ["Strong"]) }.ToDictionary(t => t.Id);

        UnitRules.TraitProblem(strong, [], traits.GetValueOrDefault).Should().BeNull();
        UnitRules.TraitProblem(strong, ["Strong"], traits.GetValueOrDefault).Should().Contain("already");
        UnitRules.TraitProblem(strong, ["Sickly"], traits.GetValueOrDefault).Should().Contain("cannot go with");
    }
}
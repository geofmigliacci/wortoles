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

    [Theory]
    [InlineData("Bob", null)]
    [InlineData("Sombre Twinky", null)] // 13, given in game
    [InlineData("Zoé-l'Ours #2", null)]
    [InlineData("   ", null)]
    [InlineData("", "at least 3")]
    [InlineData("Al", "at least 3")]
    [InlineData("Ferocious Bear", "at most 13")]
    [InlineData("Dr. Bob", "allow . in")]
    [InlineData(@"a\b", "allow \\ in")]
    [InlineData("a]b", "allow ] in")]
    [InlineData("snake_case", "allow _ in")]
    public void NameProblem_FollowsTheGamesRenameWindow(string name, string? problem)
    {
        if (problem is null)
        {
            UnitRules.NameProblem(name).Should().BeNull();
        }
        else
        {
            UnitRules.NameProblem(name).Should().Contain(problem);
        }
    }

    [Fact]
    public void NameProblem_RefusesEmojiAndSymbols_ButNotOtherAlphabets()
    {
        string[] refused = ["Bob😀", "Bob😀"[..4], "Bob⚔", "Bob★", "Bob ❤️", "Bob 1️⃣"];
        refused.Should().OnlyContain(n => UnitRules.NameProblem(n) == "Wartales cannot show emoji or symbols in a name.");
        string[] accepted = ["Željko", "Иван", "李小龙", "홍길동"];
        accepted.Should().OnlyContain(n => UnitRules.NameProblem(n) == null);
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
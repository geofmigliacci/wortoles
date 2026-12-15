using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.Domain.Tests.Units;

public class SkillTreeTests
{
    [Fact]
    public void SkillTree_OfAPony_HasNoSpecializations_AndKeepsThePrerequisites()
    {
        UnitClass pony = new("Pony", "Pony", 0, null, 0, [("Crush", null), ("DraughtHorse", 3), ("WarHorse", 3), ("Tireless", 5), ("Vigour", 5)])
        {
            Requires = new Dictionary<string, string> { ["Tireless"] = "DraughtHorse", ["Vigour"] = "WarHorse" },
        };
        GameCatalog game = new() { Classes = [pony], Skills = [.. pony.Skills.Select(s => new Skill(s.Skill, s.Skill, null, null))] };
        Unit unit = new(new Campaign(game, 1), 1) { Stored = UnitField.LearntSkills };
        unit.Load("Pony", 4, 0, 0, 0, [], ["DraughtHorse", "Tireless", "Other"], new Dictionary<string, int>(), []);

        SkillTree skills = SkillTree.Create(unit, game)!;
        skills.Specializations.Should().BeEmpty();
        skills.Tiers.Select(t => t.Level).Should().Equal(3, 5);

        skills.Toggle("Vigour");
        unit.LearntSkills.Should().Equal("Other", "WarHorse", "Vigour");
        skills.Toggle("DraughtHorse");
        unit.LearntSkills.Should().Equal("DraughtHorse", "Other");
        skills.Toggle("DraughtHorse");
        unit.LearntSkills.Should().Equal("Other");
    }

    [Fact]
    public void SkillTree_ClassSpecialisation_AllowsASecondSkillOnOneEarlierLevel()
    {
        UnitClass brute = new("Brute", "Brute", 0, null, 0,
            [("A", 2), ("B", 2), ("C", 2), ("D", 5), ("E", 5), ("Roar", 12), ("ClassSpecialization", 12)]);
        GameCatalog game = new() { Classes = [brute], Skills = [.. brute.Skills.Select(s => new Skill(s.Skill, s.Skill, null, null))] };
        Unit unit = new(new Campaign(game, 1), 1) { Stored = UnitField.LearntSkills | UnitField.UsedUpgrades };
        unit.Load("Brute", 12, 0, 0, 0, [], ["A", "D"], new Dictionary<string, int>(), []);
        SkillTree skills = SkillTree.Create(unit, game)!;
        skills.HasExtraPick.Should().BeFalse();

        skills.Toggle("ClassSpecialization");
        skills.HasExtraPick.Should().BeTrue();
        skills.Toggle("B");
        unit.LearntSkills.Should().Equal("A", "D", "B", "ClassSpecialization");
        unit.UsedUpgrades.Should().Be(3, "as in real saves, the second pick is not counted");
        skills.HasExtraPick.Should().BeFalse();

        skills.Toggle("E");
        unit.LearntSkills.Should().Equal(["A", "B", "E", "ClassSpecialization"], "only one level holds two");
        skills.Toggle("C");
        unit.LearntSkills.Should().Equal(["A", "C", "E", "ClassSpecialization"], "the third replaces the second");

        skills.Toggle("Roar");
        unit.LearntSkills.Should().Equal("A", "E", "Roar");
        unit.UsedUpgrades.Should().Be(3);
    }
}
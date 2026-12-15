using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.Domain.Tests.Units;

public class SkillImprovementsTests
{
    [Fact]
    public void AnImprovement_GoesWithItsSkill_AndComesBackAtTheSavedLevel()
    {
        Unit unit = Destroyer(("Taunt", 3));
        unit.Improvements.IsImproved("Taunt").Should().BeTrue();

        unit.Skills!.Toggle("Taunt");
        unit.Improvements.ForClass.Should().BeEmpty();
        unit.SkillLevels.Should().BeEmpty();

        unit.Skills.Toggle("Taunt");
        unit.SkillLevels.Should().Contain("Taunt", 3);

        unit.Improvements.Set("Taunt", false);
        unit.SkillLevels.Should().BeEmpty();
        unit.Improvements.Set("Taunt", true);
        unit.SkillLevels.Should().Contain("Taunt", 3);
    }

    [Fact]
    public void Set_RefusesASkillWithoutAnImprovedVersion()
    {
        Unit unit = Destroyer();

        Action improve = () => unit.Improvements.Set("Wrath", true);

        improve.Should().Throw<ArgumentException>();
        unit.SkillLevels.Should().BeEmpty();
    }

    /// <summary>A Destroyer that learned Taunt (which can be improved) from its weapon class.</summary>
    private static Unit Destroyer(params (string Skill, int Level)[] levels)
    {
        UnitClass brute = new("Brute", "Brute", 0, "Mace", 2, [("Taunt", 0), ("Wrath", 0)]);
        UnitClass destroyer = new("Destroyer", "Destroyer", 1, "Mace", 32, [("WeakeningShock", null)]);
        GameCatalog game = new()
        {
            Classes = [brute, destroyer],
            Skills = [.. brute.Skills.Concat(destroyer.Skills).Select(s => new Skill(s.Skill, s.Skill, null, null, null, s.Skill == "Taunt" ? 2 : 1))],
        };
        Unit unit = new(new Campaign(game, 128), 1) { Stored = UnitField.LearntSkills | UnitField.SkillLevels | UnitField.Class };
        unit.Load("Destroyer", 0, 0, 0, 0, [], ["Taunt"], levels.ToDictionary(l => l.Skill, l => l.Level), []);
        unit.Skills = SkillTree.Create(unit, game);
        return unit;
    }
}
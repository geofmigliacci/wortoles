namespace Wortoles.Domain.Units;

/// <summary>The values of a unit a save may or may not keep: saves from early in a game leave some out, and those cannot be edited.</summary>
[Flags]
public enum UnitField
{
    None = 0,
    Level = 1,
    Xp = 2,
    AptitudePoints = 4,
    Upgrades = 8,
    LearntSkills = 16,
    SkillLevels = 32,
    Class = 64,
    UsedUpgrades = 128,
    Traits = 256,
    Salary = 512,
    Lycanthropy = 1024,
    Name = 2048,
}
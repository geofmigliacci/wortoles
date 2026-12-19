namespace Wortoles.Domain.GameData;

/// <summary>A skill a unit can learn; <c>Vars</c> are the numbers its text refers to (<c>::value::</c>, <c>::value1::</c>). <c>MaxLevel</c> is 2 for a skill that has an improved version, else 1.</summary>
public sealed record Skill(string Id, string Name, string? Description, IconRef? Icon, IReadOnlyDictionary<string, double>? Vars = null, int MaxLevel = 1)
{
    /// <summary>The effects the game explains next to the skill.</summary>
    public IReadOnlyList<SkillNote> Notes { get; init; } = [];
}
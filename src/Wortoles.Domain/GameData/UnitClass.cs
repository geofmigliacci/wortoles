namespace Wortoles.Domain.GameData;

/// <summary>A unit class: tier 0 is the weapon class (skills in level groups), tier 1 a specialization. <c>Skills</c> keep the game's order; <c>MinLevel</c> is null for the class's own skill.</summary>
public sealed record UnitClass(string Id, string Name, int Tier, string? WeaponType, int Flags, IReadOnlyList<(string Skill, int? MinLevel)> Skills)
{
    /// <summary>Starting attribute values (Strength, Dexterity, ...); null when the game gives none.</summary>
    public IReadOnlyDictionary<string, int>? BaseAttributes { get; init; }

    /// <summary>An advanced specialization, which has skills of its own at higher levels.</summary>
    public bool IsAdvanced => (Flags & 2048) != 0;

    /// <summary>Skills that need another one picked first (a pony's level 5 skill follows its level 3 pick), skill to required skill.</summary>
    public IReadOnlyDictionary<string, string> Requires { get; init; } = new Dictionary<string, string>();

    /// <summary>The objectives that unlock a skill of this class (a Cavalier skill), skill to goal ids: the unlock goal first, then its upgrade goal.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Goals { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
}
namespace Wortoles.Domain.GameData;

/// <summary>A unit class: tier 0 is the weapon class (skills in level groups), tier 1 a specialization. <c>Skills</c> keep the game's order; <c>MinLevel</c> is null for the class's own skill.</summary>
public sealed record UnitClass(string Id, string Name, int Tier, string? WeaponType, int Flags, IReadOnlyList<(string Skill, int? MinLevel)> Skills)
{
    /// <summary>Starting attribute values (Strength, Dexterity, ...); null when the game gives none.</summary>
    public IReadOnlyDictionary<string, int>? BaseAttributes { get; init; }

    /// <summary>The picture of the class; null for one the game gives none.</summary>
    public IconRef? Icon { get; init; }

    /// <summary>What a new fighter of this class carries; null when the game gives nothing.</summary>
    public StartingGear? Gear { get; init; }

    /// <summary>An animal the game lets the player capture.</summary>
    public bool IsTameable { get; init; }

    /// <summary>A horse a fighter can ride.</summary>
    public bool IsMount { get; init; }

    /// <summary>The class this one is a variant of (an Alpha is a Wolf); null for a class of its own.</summary>
    public string? Family { get; init; }

    /// <summary>The trait every unit of the class has.</summary>
    public string? InnateTrait { get; init; }

    /// <summary>The part of the game that brings the class (Belerion); null when it is always there.</summary>
    public string? Content { get; init; }

    /// <summary>One of the nine classes a fighter starts as.</summary>
    public bool IsWeaponClass => Tier == 0 && WeaponType is not null && (Flags & 2) != 0;

    /// <summary>A class picked from another: a specialization of a weapon class or of the war horse.</summary>
    public bool IsSpecialization => Tier == 1 && (Flags & (32 | 2048)) != 0 && Skills.Count > 0;

    /// <summary>An advanced specialization, which has skills of its own at higher levels.</summary>
    public bool IsAdvanced => (Flags & 2048) != 0;

    /// <summary>Skills that need another one picked first (a pony's level 5 skill follows its level 3 pick), skill to required skill.</summary>
    public IReadOnlyDictionary<string, string> Requires { get; init; } = new Dictionary<string, string>();

    /// <summary>The objectives that unlock a skill of this class (a Cavalier skill), skill to goal ids: the unlock goal first, then its upgrade goal.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Goals { get; init; } = new Dictionary<string, IReadOnlyList<string>>();
}
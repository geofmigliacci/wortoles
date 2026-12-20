using Wortoles.Domain.Chests;

namespace Wortoles.Domain.GameData;

/// <summary>One row of the game's <c>item</c> sheet. <c>Cols</c>/<c>Rows</c> are the grid cells the item occupies in a chest.</summary>
public sealed record Item(string Kind, string Name, string? Type, IconRef? Icon, int Cols, int Rows,
    string? Description = null, IReadOnlyList<ItemStat>? Stats = null, int Rarity = 0)
{
    public double Weight { get; init; }

    /// <summary>The price of the <c>item</c> sheet; <see cref="GearRules.Price"/> adds the stars and the level of a piece of gear.</summary>
    public double Price { get; init; }

    /// <summary>The level a fighter needs to wear it whatever its own level; 0 when it depends on that level.</summary>
    public int RequireLevel { get; init; }

    public bool IsUpgradable { get; init; }

    /// <summary>What the game calls its type, such as "Bow".</summary>
    public string? TypeName { get; init; }

    public string? SkillId { get; init; }

    /// <summary>What a weapon lets its owner do, or what an armor gives.</summary>
    public Skill? Skill { get; init; }

    /// <summary>An injection that leaves a status on a lycanthrope, named like its skill. The others (the mutations) teach their skill.</summary>
    public bool LeavesStatus { get; init; }

    /// <summary>The classes that can use it; empty when any can.</summary>
    public IReadOnlyList<string> ForClasses { get; init; } = [];

    /// <summary>Goes on a weapon.</summary>
    public bool IsOil => Type == "Oil";

    /// <summary>Whether the editor may put one in a chest.</summary>
    public bool CanBeAdded => ItemRules.CategoryFor(this, out _) is not null;

    /// <summary>Added as a weapon, armor or helmet, with a quality and a level.</summary>
    public bool IsGear => ItemRules.CategoryFor(this, out _) is { } category && ItemRules.IsGear(category);
}
using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>One trait of a unit.</summary>
public sealed class UnitTrait
{
    private int level;
    private int xp;

    internal UnitTrait(int uid, string kind, int level, int xp, Trait? def)
    {
        Uid = uid;
        Kind = kind;
        this.level = level;
        this.xp = xp;
        Trait = def;
    }

    public int Uid { get; }
    public string Kind { get; }

    /// <summary>The game's name of the trait; its kind for one the game data does not know.</summary>
    public string Name => Trait?.Name ?? Kind;

    /// <summary>The description with the numbers of the current level.</summary>
    public string? Description => Trait?.DescriptionAt(Level);

    /// <summary>0 for a trait that does not level up.</summary>
    public int MaxLevel => Trait?.MaxLevel ?? 0;

    /// <summary>It holds data the rest of the save uses (a relationship holds the other character), so it cannot be removed.</summary>
    public bool IsPinned { get; internal set; }

    public int Level
    {
        get => level;
        set => level = value is >= 0 and <= 20 ? value : throw new ArgumentOutOfRangeException(nameof(value), "0..20");
    }

    public int Xp
    {
        get => xp;
        set => xp = value is >= 0 and <= 1_000_000 ? value : throw new ArgumentOutOfRangeException(nameof(value), "0..1000000");
    }

    /// <summary>The game's description of the trait; null for one the game data does not know.</summary>
    internal Trait? Trait { get; }
}
using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>A profession the unit has practised (Blacksmith, Cook...), and its level in it.</summary>
public sealed class UnitJob
{
    /// <summary>The highest level of a profession (the game's <c>MaxJobLevel</c>).</summary>
    public const int MaxLevel = 5;

    private readonly UnitTraits traits;
    private int level;

    internal UnitJob(UnitTraits traits, string kind, int level, Trait? def)
    {
        this.traits = traits;
        Kind = kind;
        this.level = level;
        Trait = def;
    }

    public string Kind { get; }

    /// <summary>The game's name of the profession; its kind for one the game data does not know.</summary>
    public string Name => Trait?.Name ?? Kind;

    /// <summary>The description with the numbers of the current level.</summary>
    public string? Description => Trait?.DescriptionAt(Level);

    /// <summary>The profession the unit has now: the game keeps it as one of its traits too.</summary>
    public bool IsCurrent => traits.Job?.Kind == Kind;

    /// <summary>1..<see cref="MaxLevel"/>; the current profession's trait follows.</summary>
    public int Level
    {
        get => level;
        set
        {
            level = value is >= 1 and <= MaxLevel ? value : throw new ArgumentOutOfRangeException(nameof(value), $"1..{MaxLevel}");
            if (IsCurrent)
            {
                traits.Job!.Level = value;
            }
        }
    }

    private Trait? Trait { get; }
}
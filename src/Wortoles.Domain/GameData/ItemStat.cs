namespace Wortoles.Domain.GameData;

/// <summary>A base bonus of an item: <c>Value</c> at level 1 and <c>UpValue</c> at level 15 (0 when it does not grow), as the game's <c>baseBonus</c> list holds them.</summary>
public sealed record ItemStat(string Attribute, double Value, double UpValue)
{
    /// <summary>The attribute's name in the game; null when the game data does not say.</summary>
    public string? Name { get; init; }

    public bool IsPercent { get; init; }

    /// <summary>Rarity and stars do not raise it.</summary>
    public bool IsFixed { get; init; }

    /// <summary>The stars an item needs to have it.</summary>
    public int MinQuality { get; init; }
}
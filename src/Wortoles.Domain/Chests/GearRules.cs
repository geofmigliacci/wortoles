using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Chests;

/// <summary>What stars, level and rarity make of a piece of gear, as the game computes it. The player's Ways and knowledge can add to it in game.</summary>
public static class GearRules
{
    /// <summary>The level at which a stat reaches its <see cref="ItemStat.UpValue"/>.</summary>
    private const int UpValueLevel = 15;

    /// <summary>The highest level an item can require.</summary>
    private const int MaxRequiredLevel = 15;

    /// <summary>The level at which an item is worth the price of the <c>item</c> sheet.</summary>
    private const int PriceLevel = 3;

    private static readonly double[] RarityFactors = [1, 1.1, 1.3, 1.5];
    private static readonly double[] QualityFactors = [1, 1.1, 1.2, 1.3];

    /// <summary>The stats of <paramref name="item"/> with its stars and level counted in. When it lists an attribute twice the last one it qualifies for wins.</summary>
    public static IReadOnlyList<ItemStat> Stats(Item item, int quality, int level) =>
    [
        .. (item.Stats ?? []).Where(s => s.MinQuality <= quality).GroupBy(s => s.Attribute).Select(g => g.Last())
            .Select(s => s with { Value = Value(item, s, Stars(quality), level), UpValue = 0 }),
    ];

    /// <summary>The level a fighter needs to wear it.</summary>
    public static int RequiredLevel(Item item, int level)
    {
        if (item.RequireLevel > 0)
        {
            return item.RequireLevel;
        }

        return level > 2 ? Math.Min(level - 1, MaxRequiredLevel) : 0;
    }

    /// <summary>The price everything else in the game starts from: merchants pay a part of it, which grows with the player's knowledge.</summary>
    public static int Price(Item item, int quality, int level)
    {
        double levelFactor = level < PriceLevel
            ? 1 - ((PriceLevel - level) * 0.15)
            : 1 + (Math.Pow((level - PriceLevel) / 10.0, 0.8) * 0.8);
        return Round(item.Price * QualityFactors[Stars(quality)] * levelFactor / 10) * 10;
    }

    private static int Value(Item item, ItemStat stat, int quality, int level)
    {
        double value = stat.Value;
        if (stat.UpValue != 0 && stat.Value != 0)
        {
            value = Round(value * Math.Pow(stat.UpValue / stat.Value, (level - 1) / (UpValueLevel - 1.0)));
        }

        int result = (int)Math.Floor(value);
        if (stat.Attribute == "Guard")
        {
            result += quality + Math.Min(item.Rarity, 2);
        }

        if (stat.IsFixed)
        {
            return result;
        }

        if (item.Rarity > 0)
        {
            result = Math.Max(Round(value * RarityFactors[item.Rarity]), result + Math.Min(item.Rarity, 2));
        }

        if (quality > 0)
        {
            bool helmet = ItemRules.CategoryFor(item, out _) == ItemCategory.Helmet;
            result = Math.Max(Round(result * (QualityFactors[quality] + (helmet ? 0.2 : 0))), result + quality);
        }

        return result;
    }

    /// <summary>The foes' own quality, 10, is above the stars and adds nothing by itself.</summary>
    private static int Stars(int quality) => quality > ChestItem.MaxQuality ? 0 : quality;

    /// <summary>The game rounds halves up.</summary>
    private static int Round(double value) => (int)Math.Floor(value + 0.5);
}
using System.Globalization;

using Avalonia.Media;

using Wortoles.App.Services;
using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>What the card shows of an item with the given stars and level, in the chest or about to be added.</summary>
/// <param name="name">Its name, also for an item the game data does not know.</param>
public sealed class ItemDetails(string name, Item? item, bool isGear, int quality, int level, IItemIconProvider icons)
{
    /// <summary>How large the card draws one cell of the chest: two of them fill the picture's frame.</summary>
    private const int Cell = 52;

    private static readonly string[] RarityNames = ["Common", "Uncommon", "Rare", "Legendary"];

    public string Name => name;
    public string? Description => item?.Description;

    /// <summary>"Bow · Legendary · Upgradable", as under the stats in the game.</summary>
    public string? Kind => item is { IsUpgradable: true } && isGear ? $"{TypeLine(item, isGear)} · Upgradable" : TypeLine(item, isGear);

    /// <summary>Its stats, then what a piece of gear needs, weighs and is worth.</summary>
    public IReadOnlyList<ItemFact> Facts { get; } = item is null ? [] : [.. FactsOf(item, isGear, quality, level)];

    public IImage? Icon => icons.GetIcon(item?.Icon);

    /// <summary>Its picture keeps the proportions of the chest: a one-cell item is half as high as an armor.</summary>
    public double IconWidth => (item?.Cols ?? 1) * Cell;

    public double IconHeight => (item?.Rows ?? 1) * Cell;
    public IImage? RarityBackground => icons.GetRarityBackground(item?.Rarity ?? 0);
    public IImage? Stars => icons.GetStars(quality);
    public IImage? SkillIcon => icons.GetIcon(item?.Skill?.Icon);

    /// <summary>The game leaves the effect of some accessories without a name.</summary>
    public string? SkillName => item?.Skill is { } skill && skill.Name == skill.Id ? "Effect" : item?.Skill?.Name;

    public string? SkillDescription => GameText.PlainText(item?.Skill?.Description);
    public IReadOnlyList<SkillNoteRow> SkillNotes => [.. (item?.Skill?.Notes ?? []).Select(n => new SkillNoteRow(n.Name, n.Description, icons.GetIcon(n.Icon)))];
    public bool HasSkillNotes => item?.Skill is { Notes.Count: > 0 };
    public bool HasSkill => SkillDescription is not null;
    public bool HasDescription => !string.IsNullOrEmpty(Description);
    public bool HasFacts => Facts.Count > 0;

    /// <summary>"Bow · Legendary"; only gear says its rarity.</summary>
    public static string? TypeLine(Item? item, bool isGear) =>
        item is not null && isGear ? string.Join(" · ", new[] { item.TypeName, RarityNames[item.Rarity] }.OfType<string>()) : item?.TypeName;

    private static IEnumerable<ItemFact> FactsOf(Item item, bool isGear, int quality, int level)
    {
        foreach (ItemStat stat in isGear ? GearRules.Stats(item, quality, level) : item.Stats ?? [])
        {
            yield return new(ItemStatText.Value(stat), ItemStatText.Name(stat), true);
        }

        if (isGear)
        {
            int required = GearRules.RequiredLevel(item, level);
            yield return new(required > 0 ? $"{required}" : "None", "Required level", false);
            yield return new(item.Weight.ToString("0.##", CultureInfo.InvariantCulture), "Weight", false);
            yield return new($"{GearRules.Price(item, quality, level)}", "Base price", false);
        }
    }
}
using Wortoles.Domain.Chests;

namespace Wortoles.Domain.GameData;

/// <summary>One row of the game's <c>item</c> sheet. <c>Cols</c>/<c>Rows</c> are the grid cells the item occupies in a chest.</summary>
public sealed record Item(string Kind, string Name, string? Type, IconRef? Icon, int Cols, int Rows,
    string? Description = null, IReadOnlyList<ItemStat>? Stats = null, int Rarity = 0)
{
    /// <summary>Goes on a weapon.</summary>
    public bool IsOil => Type == "Oil";

    /// <summary>Whether the editor may put one in a chest.</summary>
    public bool CanBeAdded => ItemRules.CategoryFor(this, out _) is not null;

    /// <summary>Added as a weapon, armor or helmet, with a quality and a level.</summary>
    public bool IsGear => ItemRules.CategoryFor(this, out _) is { } category && ItemRules.IsGear(category);
}
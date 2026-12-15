using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Chests;

/// <summary>The item object itself. Coop chests can hold the same one, so its values are shared; where it sits and how many there are is not.</summary>
internal sealed class ItemState
{
    public required int Uid { get; init; }
    public required string Kind { get; init; }
    public required ItemCategory Category { get; init; }
    public Item? Item { get; init; }
    public int Quality { get; set; }
    public int Level { get; set; }
    public int Usage { get; set; }

    /// <summary>Null when the item has no oil list.</summary>
    public IReadOnlyList<ItemOil>? Oils { get; set; }

    /// <summary>The reinforcements in the armor's slots; null when the item has no slots.</summary>
    public IReadOnlyList<ItemLayer>? Layers { get; set; }
}
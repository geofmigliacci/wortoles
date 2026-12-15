using Wortoles.Domain.GameData;
using Wortoles.Domain.Wallet;

namespace Wortoles.Domain.Chests;

/// <summary>A player's chest: a grid <see cref="Width"/> cells wide; items span several cells.</summary>
public sealed class Chest
{
    private readonly Campaign campaign;
    private readonly List<ChestItem> items = [];

    internal Chest(Campaign campaign, int width, int cellCount, int maxSize)
    {
        this.campaign = campaign;
        Width = width;
        CellCount = cellCount;
        MaxSize = maxSize;
    }

    public int Width { get; }

    /// <summary>The cells the save holds; items moved or added past them make it grow when written.</summary>
    public int CellCount { get; }

    /// <summary>The most cells the chest may have; 0 or less when there is no limit.</summary>
    public int MaxSize { get; }

    public int Rows => Width <= 0 ? 0 : (CellCount + Width - 1) / Width;

    /// <summary>The saved items in cell order, then the added ones in the order they were added.</summary>
    public IReadOnlyList<ChestItem> Items => items;

    /// <summary>Item uid per cell, 0 when empty.</summary>
    public IReadOnlyList<int> CellItems => Grid(without: null);

    /// <summary>Why this save cannot take a new item of a category; no entry when it can.</summary>
    internal Dictionary<ItemCategory, string> Refusals { get; } = [];

    /// <summary>Whether an item of <paramref name="cols"/> x <paramref name="rows"/> fits with its top-left at <paramref name="cell"/>, ignoring <paramref name="moving"/>.</summary>
    public bool CanPlace(int cell, int cols, int rows, ChestItem? moving = null) =>
        cell >= 0 && Fits(Grid(moving), cell, cols, rows);

    /// <summary>
    /// Moves an item to another cell (its top-left). Throws <see cref="InvalidOperationException"/> when it does not fit,
    /// following the game's placement rule; the chest is left as it was.
    /// </summary>
    public void Move(ChestItem item, int cell)
    {
        if (!items.Contains(item))
        {
            throw new InvalidOperationException("The item was deleted.");
        }

        if (cell < 0 || (cell % Width) + item.Cols > Width)
        {
            throw new InvalidOperationException("The item does not fit there.");
        }

        if (MaxSize > 0 && Math.Max(Grid(without: null).Count, LastCell(cell, item.Rows) + 1) > MaxSize)
        {
            throw new InvalidOperationException("The chest has a cell limit and it is used up.");
        }

        if (!CanPlace(cell, item.Cols, item.Rows, item))
        {
            throw new InvalidOperationException("The item does not fit there.");
        }

        item.Cell = cell;
    }

    /// <summary>Takes an item out of the chest; one the save mentions elsewhere (equipped by a unit) is refused.</summary>
    public void Remove(ChestItem item)
    {
        if (item.IsHeldElsewhere)
        {
            throw new InvalidOperationException("This item is also held elsewhere in the save (for example equipped by a unit). Unequip it in the game first.");
        }

        if (!items.Remove(item))
        {
            throw new KeyNotFoundException($"Item {item.ItemUid} is not in this chest.");
        }
    }

    /// <summary>
    /// Adds a new item at <paramref name="at"/>, or in the first place that takes it after the last row the chest already uses.
    /// </summary>
    public ChestItem Add(Item def, int count, int quality = 0, int level = 0, int? at = null)
    {
        ItemCategory category = ItemRules.CategoryFor(def, out string? why) ?? throw new NotSupportedException(why);
        if (Refusals.TryGetValue(category, out string? refusal))
        {
            throw new NotSupportedException(refusal);
        }

        if (count < 1 || count > WalletRules.MaxCount)
        {
            throw new ArgumentOutOfRangeException(nameof(count), $"1..{WalletRules.MaxCount}");
        }

        bool gear = ItemRules.IsGear(category);
        if (gear && (quality is < 0 or > ChestItem.MaxQuality || level is < ChestItem.MinLevel or > ChestItem.MaxLevel))
        {
            throw new ArgumentOutOfRangeException(nameof(quality), $"Stars must be 0-{ChestItem.MaxQuality} and level {ChestItem.MinLevel}-{ChestItem.MaxLevel}.");
        }

        if (def.Cols > Width)
        {
            throw new InvalidOperationException("The item is wider than the chest.");
        }

        int cell = at ?? FreeCell(def.Cols, def.Rows);
        if (at is not null && !CanPlace(cell, def.Cols, def.Rows))
        {
            throw new InvalidOperationException("The item does not fit there.");
        }

        if (MaxSize > 0 && Math.Max(Grid(without: null).Count, LastCell(cell, def.Rows) + 1) > MaxSize)
        {
            throw new InvalidOperationException("The chest has a cell limit and it is used up.");
        }

        ItemState state = new()
        {
            Uid = campaign.NewUid(),
            Kind = def.Kind,
            Category = category,
            Item = def,
            Quality = gear ? quality : 0,
            Level = gear ? level : 0,
            Oils = category == ItemCategory.Weapon ? [] : null,
        };
        ChestItem item = new(state, Width, cell, count, isNew: true);
        items.Add(item);
        return item;
    }

    /// <summary>Puts the reinforcement <paramref name="kind"/> (an <c>ArmorLayer</c> item) in a free slot of <paramref name="armor"/>.</summary>
    public ItemLayer AddLayer(ChestItem armor, string kind)
    {
        if (campaign.Catalog.Find(kind) is not { Type: "ArmorLayer" })
        {
            throw new ArgumentException($"{kind} is not an armor reinforcement.", nameof(kind));
        }

        if (Refusals.TryGetValue(ItemCategory.Plain, out string? refusal))
        {
            throw new NotSupportedException(refusal); // a reinforcement is written as a plain item
        }

        ItemLayer layer = new(campaign.NewUid(), kind);
        armor.AddLayer(layer);
        return layer;
    }

    internal void Load(ChestItem item) => items.Add(item);

    /// <summary>The cell of a tall item's last row; its own cell when it is one row.</summary>
    private int LastCell(int cell, int rows) => Math.Max(cell, ((cell / Width) + rows - 1) * Width);

    /// <summary>The first free place from the row after the saved cells, leaving a blank row when the last one is used.</summary>
    private int FreeCell(int cols, int rows)
    {
        List<int> saved = Grid(without: null, newOnes: false);
        int start = (CellCount + Width - 1) / Width * Width;
        if (Enumerable.Range(Math.Max(0, start - Width), Math.Min(Width, start)).Any(i => i < saved.Count && saved[i] != 0))
        {
            start += Width;
        }

        List<int> grid = Grid(without: null);
        for (int cell = start; cell <= Math.Max(start, grid.Count) + (3 * Width); cell++)
        {
            if (Fits(grid, cell, cols, rows))
            {
                return cell;
            }
        }

        throw new InvalidOperationException("No free place found in the chest.");
    }

    private bool Fits(IReadOnlyList<int> grid, int cell, int cols, int rows) =>
        ChestLayout.CanPlace(grid, Width, cell % Width, cell / Width, cols, rows, SizeOf);

    private (int Cols, int Rows) SizeOf(int uid)
    {
        ChestItem item = items.First(i => i.ItemUid == uid);
        return (item.Cols, item.Rows);
    }

    private List<int> Grid(ChestItem? without, bool newOnes = true)
    {
        List<int> grid = [.. Enumerable.Repeat(0, CellCount)];
        foreach (ChestItem item in items)
        {
            if (item == without || (item.IsNew && !newOnes))
            {
                continue;
            }

            while (grid.Count <= LastCell(item.Cell, item.Rows))
            {
                grid.Add(0);
            }

            grid[item.Cell] = item.ItemUid;
        }

        return grid;
    }
}
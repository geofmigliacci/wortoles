using Wortoles.Domain.GameData;
using Wortoles.Domain.Wallet;

namespace Wortoles.Domain.Chests;

/// <summary>An item sitting in a player's chest. <see cref="Cell"/> is the array index of its top-left grid cell; <see cref="Chest.Move"/> changes it.</summary>
public sealed class ChestItem
{
    public const int MaxUsage = 100_000;
    public const int MaxQuality = 3;
    public const int MinLevel = 1;
    public const int MaxLevel = 17;

    /// <summary>The most reinforcements an armor takes (the game's "3 maximum"); how many slots it opens below that is not checked.</summary>
    public const int MaxLayers = 3;

    /// <summary>The most oils a weapon takes: the second needs level 7 of the Path of Mystery, which is not checked.</summary>
    public const int MaxOils = 2;

    private readonly ItemState state;
    private readonly int chestWidth;
    private int count;

    internal ChestItem(ItemState state, int chestWidth, int cell, int count, bool isNew)
    {
        this.state = state;
        this.chestWidth = chestWidth;
        Cell = cell;
        this.count = count;
        IsNew = isNew;
    }

    public int ItemUid => state.Uid;
    public string Kind => state.Kind;

    /// <summary>The game's name of the item; its kind for one the game data does not know.</summary>
    public string Name => Item?.Name ?? Kind;

    public string? Description => Item?.Description;
    public IconRef? Icon => Item?.Icon;
    public int Rarity => Item?.Rarity ?? 0;
    public IReadOnlyList<ItemStat> Stats => Item?.Stats ?? [];
    public ItemCategory Category => state.Category;
    public int Cell { get; internal set; }
    public int Column => Cell % chestWidth;
    public int Row => Cell / chestWidth;

    /// <summary>Grid cells the item covers.</summary>
    public int Cols => Item?.Cols ?? 1;

    public int Rows => Item?.Rows ?? 1;

    /// <summary>Being added: the save does not hold it yet.</summary>
    public bool IsNew { get; }

    /// <summary>The save mentions the item somewhere else too (a unit has it equipped), so it cannot be removed.</summary>
    public bool IsHeldElsewhere { get; internal set; }

    /// <summary>Whether it carries stars and a level.</summary>
    public bool IsGear => ItemRules.IsGear(Category) || Category == ItemCategory.Quality;

    public bool IsWeapon => Category == ItemCategory.Weapon;
    public bool IsConsumable => Category == ItemCategory.Consumable;

    public int Count
    {
        get => count;
        set
        {
            if (value < 1 || value > WalletRules.MaxCount)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"1..{WalletRules.MaxCount}");
            }

            count = value;
        }
    }

    public int Quality => state.Quality;
    public int Level => state.Level;

    public int Usage
    {
        get => state.Usage;
        set
        {
            if (value is < 0 or > MaxUsage)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"0..{MaxUsage}");
            }

            if (!IsConsumable)
            {
                throw new InvalidOperationException("Only consumables have a usage counter.");
            }

            state.Usage = value;
        }
    }

    public IReadOnlyList<ItemOil>? Oils => state.Oils;

    public IReadOnlyList<ItemLayer> Layers => state.Layers ?? [];

    /// <summary>A body armor already in the save: shields and helmets take no reinforcement, and a new item is written without any.</summary>
    public bool CanHaveLayers => !IsNew && state.Layers is not null && Item?.Type is "Armor" or "ArmorLight" or "ArmorMedium" or "ArmorHeavy" or "HorseArmor";

    /// <summary>The game's description of the item; null for a kind the game data does not know.</summary>
    internal Item? Item => state.Item;

    /// <summary>Sets stars (0-3) and level (1-17) of an item that has them.</summary>
    public void SetGear(int quality, int level)
    {
        if (quality is < 0 or > MaxQuality)
        {
            throw new ArgumentOutOfRangeException(nameof(quality), $"0..{MaxQuality}");
        }

        if (level is < MinLevel or > MaxLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(level), $"{MinLevel}..{MaxLevel}");
        }

        if (!IsGear)
        {
            throw new InvalidOperationException("This item has no stars and level.");
        }

        state.Quality = quality;
        state.Level = level;
    }

    /// <summary>
    /// Replaces the oils on a weapon. Only <c>Persistent</c> oils can be written: that is the only duration real saves hold,
    /// and the only layout that was checked.
    /// </summary>
    public void SetOils(IReadOnlyList<ItemOil> oils)
    {
        if (!IsWeapon)
        {
            throw new InvalidOperationException("Only weapons take oils.");
        }

        if (oils.Any(o => string.IsNullOrWhiteSpace(o.Id) || o.Duration != "Persistent"))
        {
            throw new NotSupportedException("Only named, Persistent oils can be written.");
        }

        state.Oils = [.. oils];
    }

    public void RemoveLayer(ItemLayer layer)
    {
        if (!Layers.Contains(layer))
        {
            throw new ArgumentException("The reinforcement is not on this armor.", nameof(layer));
        }

        state.Layers = [.. Layers.Where(l => l != layer)];
    }

    /// <summary>Called by <see cref="Chest.AddLayer"/>, which checks the reinforcement and gives it its uid.</summary>
    internal void AddLayer(ItemLayer layer)
    {
        if (!CanHaveLayers)
        {
            throw new InvalidOperationException("Only a body armor already in the save takes reinforcements.");
        }

        if (Layers.Count >= MaxLayers)
        {
            throw new InvalidOperationException($"An armor takes at most {MaxLayers} reinforcements.");
        }

        state.Layers = [.. Layers, layer];
    }
}
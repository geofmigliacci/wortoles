using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Services;
using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Wallet;

namespace Wortoles.App.Pages.Inventory;

/// <summary>One item of the grid. Its values are the <see cref="Item"/>'s; a new one has fixed fields (delete and add it again to change them).</summary>
public sealed partial class ChestTileRow : ObservableObject
{
    public const int Cell = 72;

    private readonly IItemIconProvider icons;
    private readonly IItemEffectText effects;
    private readonly Func<string, Item?> find;
    private readonly IReadOnlyList<Item> oilItems;
    private readonly IReadOnlyList<Item> layerItems;
    private readonly Func<string, ItemLayer> addLayer;
    private readonly Action edited;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TileOpacity))] private bool isDragging;

    /// <summary>Shown faded because it does not match the chest's search.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(TileOpacity))] private bool isDimmed;

    /// <param name="find">The game's item of a kind, for its card and for the names and pictures of oils and reinforcements.</param>
    /// <param name="addLayer">Puts a reinforcement of the given kind on this armor (the chest gives it its uid).</param>
    public ChestTileRow(ChestItem item, IItemIconProvider icons, IItemEffectText effects, Func<string, Item?> find, IReadOnlyList<Item> oilItems, IReadOnlyList<Item> layerItems,
        Func<string, ItemLayer> addLayer, Action edited)
    {
        Item = item;
        this.icons = icons;
        this.effects = effects;
        this.find = find;
        this.oilItems = oilItems;
        this.layerItems = layerItems;
        this.addLayer = addLayer;
        this.edited = edited;
        Icon = icons.GetIcon(item.Icon);
        RarityBackground = icons.GetRarityBackground(item.Rarity);
    }

    public ChestItem Item { get; }
    public IImage? Icon { get; }
    public IImage? RarityBackground { get; }
    public string Name => Item.Name;

    /// <summary>What its card shows; a new one after each change of stars or level.</summary>
    public ItemDetails Details => new(Name, find(Item.Kind), IsGear, Quality, Level, icons);

    public bool IsNew => Item.IsNew;
    public bool IsEditable => !IsNew;
    public bool IsGear => Item.IsGear;
    public bool IsWeapon => Item.IsWeapon;
    public bool IsConsumable => Item.IsConsumable;

    public int Column => Item.Column;
    public int Row => Item.Row;
    public int Cols => Item.Cols;
    public int Rows => Item.Rows;
    public double X => Column * Cell;
    public double Y => Row * Cell;
    public double Width => Cols * Cell;
    public double Height => Rows * Cell;
    public double TileOpacity => IsDragging ? 0.4 : IsDimmed ? 0.2 : 1;
    public bool ShowCount => Count > 1;

    public int Count
    {
        get => Item.Count;
        set
        {
            int wanted = Math.Clamp(value, 1, WalletRules.MaxCount);
            if (IsEditable && wanted != Item.Count)
            {
                Item.Count = wanted;
                Edited(nameof(Count), nameof(ShowCount));
            }
        }
    }

    public int Quality
    {
        get => Item.Quality;
        set => SetGear(Math.Clamp(value, 0, ChestItem.MaxQuality), Item.Level, nameof(Quality));
    }

    public int Level
    {
        get => Item.Level;
        set => SetGear(Item.Quality, value, nameof(Level));
    }

    public int Usage
    {
        get => Item.Usage;
        set
        {
            int wanted = Math.Clamp(value, 0, ChestItem.MaxUsage);
            if (IsEditable && IsConsumable && wanted != Item.Usage)
            {
                Item.Usage = wanted;
                Edited(nameof(Usage));
            }
        }
    }

    public IReadOnlyList<AttachmentEntry> Oils => [.. OilIds.Select(id => Entry(id, () => SetOils(OilIds.Where(i => i != id))))];
    public bool HasOils => OilIds.Count > 0;

    /// <summary>The oils not on this weapon yet.</summary>
    public IReadOnlyList<Item> AddableOils => [.. oilItems.Where(o => !OilIds.Contains(o.Kind))];
    public bool CanAddOil => OilIds.Count < ChestItem.MaxOils && AddableOils.Count > 0;
    public string OilsHeader { get; } = $"Oils (up to {ChestItem.MaxOils})";
    public IReadOnlyList<string> OilIds => [.. (Item.Oils ?? []).Select(o => o.Id)];

    public IReadOnlyList<AttachmentEntry> Layers => [.. Item.Layers.Select(l => Entry(l.Kind, () => ChangeLayers(() => Item.RemoveLayer(l))))];
    public bool CanHaveLayers => Item.CanHaveLayers;
    public bool HasLayers => Item.Layers.Count > 0;
    public IReadOnlyList<Item> AddableLayers => layerItems;
    public bool CanAddLayer => Item.CanHaveLayers && Item.Layers.Count < ChestItem.MaxLayers && layerItems.Count > 0;
    public string LayersHeader { get; } = $"Reinforcements (up to {ChestItem.MaxLayers})";

    /// <summary>The pictures of the oils and reinforcements on the item, shown small on its tile.</summary>
    public IReadOnlyList<IImage> Attachments => [.. OilIds.Concat(Item.Layers.Select(l => l.Kind)).Select(k => find(k) is { } def ? icons.GetIcon(def) : null).OfType<IImage>()];

    /// <summary>The game's picture of its stars, shown small on its tile; null without any.</summary>
    public IImage? Stars => icons.GetStars(Quality);

    /// <summary>Replaces the oils on this weapon.</summary>
    public void SetOils(IEnumerable<string> ids)
    {
        Item.SetOils([.. ids.Select(id => new ItemOil(id))]);
        Edited(nameof(Oils), nameof(HasOils), nameof(OilIds), nameof(AddableOils), nameof(CanAddOil), nameof(Attachments));
    }

    public void AddOil(string kind) => SetOils([.. OilIds, kind]);

    public void AddLayer(string kind) => ChangeLayers(() => addLayer(kind));

    /// <summary>Called after the item moved in its chest.</summary>
    public void Moved()
    {
        foreach (string property in new[] { nameof(Column), nameof(Row), nameof(X), nameof(Y) })
        {
            OnPropertyChanged(property);
        }
    }

    private AttachmentEntry Entry(string kind, Action remove) =>
        find(kind) is { } def ? new(kind, def.Name, effects.Describe(def), icons.GetIcon(def), remove) : new(kind, kind, null, null, remove);

    private void ChangeLayers(Action change)
    {
        change();
        Edited(nameof(Layers), nameof(HasLayers), nameof(CanAddLayer), nameof(Attachments));
    }

    private void SetGear(int quality, int level, string property)
    {
        level = Math.Clamp(level, ChestItem.MinLevel, ChestItem.MaxLevel);
        bool same = property == nameof(Quality) ? quality == Item.Quality : level == Item.Level;
        if (IsEditable && IsGear && !same)
        {
            Item.SetGear(quality, level);
            Edited(nameof(Quality), nameof(Level), nameof(Details), nameof(Stars));
        }
    }

    private void Edited(params string[] properties)
    {
        foreach (string property in properties)
        {
            OnPropertyChanged(property);
        }

        edited();
    }
}
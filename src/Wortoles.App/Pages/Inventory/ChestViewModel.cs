using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;

namespace Wortoles.App.Pages.Inventory;

/// <summary>The party chest as a game-style grid, one player's at a time. Every change goes straight to the <see cref="Chest"/>.</summary>
public partial class ChestViewModel(IItemIconProvider icons, IItemEffectText effects, IDialogService dialogs) : PlayerScopedViewModel<Player>, ISaveSection
{
    private GameCatalog? catalog;
    private Player? shown;
    private ChestTileRow? dragging;
    private IReadOnlyList<Item> oils = [];
    private IReadOnlyList<Item> layers = [];

    [ObservableProperty] private bool dropValid;
    [ObservableProperty] private bool dropVisible;
    [ObservableProperty] private double dropX;
    [ObservableProperty] private double dropY;
    [ObservableProperty] private double dropWidth;
    [ObservableProperty] private double dropHeight;
    [ObservableProperty] private ChestTileRow? selectedTile;

    /// <summary>The tile being dragged, shown as a ghost image at (<see cref="GhostX"/>, <see cref="GhostY"/>); null when no drag is going on.</summary>
    [ObservableProperty] private ChestTileRow? dragTile;
    [ObservableProperty] private double ghostX;
    [ObservableProperty] private double ghostY;
    [ObservableProperty] private bool canAdd;

    /// <summary>Items whose name does not contain this are faded; empty shows them all.</summary>
    [ObservableProperty] private string search = string.Empty;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(WidthPx), nameof(HeightPx))] private int columns;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HeightPx))] private int gridRows;

    /// <summary>Raised when an edit is made, so the owner can refresh its dirty state.</summary>
    public event Action? EditsChanged;

    /// <summary>Raised with a message when an edit cannot be done (for example no free place in the chest).</summary>
    public event Action<string>? Failed;

    public ObservableCollection<ChestTileRow> Tiles { get; } = [];

    /// <summary>Says that the search matches no item of this chest; null when it does, or when there is no search.</summary>
    public EmptyNotice? Notice => Search.Trim() is { Length: > 0 } text && Tiles.All(t => t.IsDimmed)
        ? new(FASymbol.Find, $"No result for \"{text}\"", "No item of this chest has this name.", "Clear search", ClearSearchCommand)
        : null;

    public double WidthPx => Columns * ChestTileRow.Cell;
    public double HeightPx => GridRows * ChestTileRow.Cell;

    private Chest? Current => shown?.Chest;

    public Task LoadAsync(Campaign? campaign, GameCatalog? catalog)
    {
        this.catalog = catalog;
        SelectedTile = null;
        SelectedPlayer = null;
        shown = null;
        Tiles.Clear();
        Players.Clear();
        foreach (Player player in campaign?.Players.Where(p => p.Chest is not null) ?? [])
        {
            Players.Add(player);
        }

        PlayersChanged();
        oils = catalog is null ? [] : [.. catalog.Items.Where(i => i.IsOil).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)];
        layers = catalog is null ? [] : [.. catalog.Items.Where(i => i.Type == "ArmorLayer").OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)];
        CanAdd = Players.Count > 0;
        if (Players.Count == 0)
        {
            Columns = 0;
            GridRows = 0;
        }
        else
        {
            SelectedPlayer = Players[0];
        }

        return Task.CompletedTask;
    }

    public object? CaptureView() => SelectedPlayer is { } p ? (p.PlayerUid, SelectedTile?.Item.ItemUid) : null;

    public void RestoreView(object? state)
    {
        if (state is (int player, var item) && Players.FirstOrDefault(p => p.PlayerUid == player) is { } same)
        {
            SelectedPlayer = same;
            SelectedTile = item is int uid ? Tiles.FirstOrDefault(t => t.Item.ItemUid == uid) : null;
        }
    }

    /// <summary>True when <paramref name="tile"/> fits with its top-left cell at (<paramref name="col"/>, <paramref name="row"/>) among the other tiles.</summary>
    public bool CanDrop(ChestTileRow tile, int col, int row) =>
        Columns > 0 && col >= 0 && row >= 0 && col + tile.Cols <= Columns && row + tile.Rows <= GridRows
        && Current!.CanPlace((row * Columns) + col, tile.Cols, tile.Rows, tile.Item);

    public void BeginDrag(ChestTileRow tile)
    {
        dragging = tile;
        DragTile = tile;
        tile.IsDragging = true;
    }

    /// <summary>Puts the ghost image's top-left corner at (<paramref name="x"/>, <paramref name="y"/>) in grid pixels, held inside the grid.</summary>
    public void MoveGhost(double x, double y)
    {
        GhostX = Math.Clamp(x, 0, Math.Max(0, WidthPx - (dragging?.Width ?? 0)));
        GhostY = Math.Clamp(y, 0, Math.Max(0, HeightPx - (dragging?.Height ?? 0)));
    }

    /// <summary>Shows the outline for the cell under the pointer, held inside the grid: gold when the tile fits there, red when it does not.</summary>
    public void HoverDrop(int col, int row)
    {
        if (dragging is not { } tile)
        {
            return;
        }

        col = Math.Clamp(col, 0, Math.Max(0, Columns - tile.Cols));
        row = Math.Clamp(row, 0, Math.Max(0, GridRows - tile.Rows));
        DropX = col * ChestTileRow.Cell;
        DropY = row * ChestTileRow.Cell;
        DropWidth = tile.Width;
        DropHeight = tile.Height;
        DropValid = CanDrop(tile, col, row);
        DropVisible = true;
    }

    /// <summary>Ends the drag. When <paramref name="commit"/> is set the tile moves if the outline was valid.</summary>
    public void Drop(bool commit)
    {
        ChestTileRow? tile = dragging;
        bool shown = DropVisible;
        bool valid = DropValid;
        int col = (int)Math.Round(DropX / ChestTileRow.Cell);
        int row = (int)Math.Round(DropY / ChestTileRow.Cell);
        dragging = null;
        DragTile = null;
        DropVisible = false;
        if (tile is null)
        {
            return;
        }

        tile.IsDragging = false;
        if (!commit || !shown)
        {
            return;
        }

        if (valid)
        {
            _ = TryMove(tile, col, row);
        }
        else if (col != tile.Column || row != tile.Row)
        {
            Failed?.Invoke("The item does not fit there.");
        }
    }

    /// <summary>Moves <paramref name="tile"/> so its top-left cell is (<paramref name="col"/>, <paramref name="row"/>). Returns false when it does not fit.</summary>
    public bool TryMove(ChestTileRow tile, int col, int row)
    {
        if (Current is not { } chest || !CanDrop(tile, col, row))
        {
            return false;
        }

        if (col == tile.Column && row == tile.Row)
        {
            return true;
        }

        try
        {
            chest.Move(tile.Item, (row * Columns) + col);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException)
        {
            Failed?.Invoke(e.Message);
            return false;
        }

        tile.Moved();
        GridRows = Math.Max(GridRows, row + tile.Rows + 2);
        EditsChanged?.Invoke();
        return true;
    }

    protected override void OnPlayerSelected(Player? value)
    {
        if (value is not null && value != shown)
        {
            Show(value);
        }
    }

    /// <summary>Switches the grid to another player's chest.</summary>
    private void Show(Player player)
    {
        Drop(commit: false);
        SelectedTile = null;
        shown = player;
        Tiles.Clear();
        foreach (ChestItem item in Current!.Items)
        {
            Tiles.Add(Tile(item));
        }

        Columns = Current.Width;
        GridRows = 0;
        RefreshRows();
        OnPropertyChanged(nameof(Notice));
    }

    partial void OnSearchChanged(string value)
    {
        foreach (ChestTileRow tile in Tiles)
        {
            Dim(tile);
        }

        OnPropertyChanged(nameof(Notice));
    }

    private ChestTileRow Tile(ChestItem item)
    {
        ChestTileRow tile = new(item, icons, effects, kind => catalog?.Find(kind), oils, layers, kind => Current!.AddLayer(item, kind), () => EditsChanged?.Invoke());
        Dim(tile);
        return tile;
    }

    private void Dim(ChestTileRow tile) => tile.IsDimmed = Search.Trim().Length > 0 && !tile.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase);

    /// <summary>Two free rows under the last item; the grid never shrinks while it is shown.</summary>
    private void RefreshRows() =>
        GridRows = Math.Max(GridRows, Math.Max(6, Math.Max(Current!.Rows, Tiles.Count == 0 ? 0 : Tiles.Max(t => t.Row + t.Rows)) + 2));

    [RelayCommand]
    private void ClearSearch() => Search = string.Empty;

    [RelayCommand]
    private void DeleteSelected()
    {
        if (SelectedTile is not { } tile)
        {
            return;
        }

        try
        {
            Current!.Remove(tile.Item);
        }
        catch (InvalidOperationException e)
        {
            Failed?.Invoke(e.Message);
            return;
        }

        SelectedTile = null;
        Tiles.Remove(tile);
        OnPropertyChanged(nameof(Notice));
        EditsChanged?.Invoke();
    }

    [RelayCommand]
    private async Task AddOilAsync()
    {
        if (SelectedTile is { } tile && await PickAttachmentAsync("Add oil", tile.AddableOils) is { } oil)
        {
            tile.AddOil(oil.Kind);
        }
    }

    [RelayCommand]
    private async Task AddLayerAsync()
    {
        if (SelectedTile is { } tile && await PickAttachmentAsync("Add reinforcement", tile.AddableLayers) is { } layer)
        {
            tile.AddLayer(layer.Kind);
        }
    }

    private async Task<Item?> PickAttachmentAsync(string title, IReadOnlyList<Item> choices)
    {
        AddItemViewModel dialog = new(choices, icons, effects);
        return await dialogs.PickAttachmentAsync(title, dialog) ? dialog.Selected?.Item : null;
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (Current is not { } chest)
        {
            return;
        }

        AddItemViewModel dialog = new(catalog?.Items ?? [], icons);
        if (!await dialogs.PickItemAsync(dialog) || dialog.Selected is not { } pick)
        {
            return;
        }

        try
        {
            Tiles.Add(Tile(chest.Add(pick.Item, dialog.Count, dialog.Quality, dialog.Level)));
            OnPropertyChanged(nameof(Notice));
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException or ArgumentOutOfRangeException)
        {
            Failed?.Invoke(e.Message);
            return;
        }

        RefreshRows();
        EditsChanged?.Invoke();
    }

}
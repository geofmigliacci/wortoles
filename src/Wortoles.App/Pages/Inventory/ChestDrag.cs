using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Pages.Inventory;

/// <summary>A tile dragged over the chest's grid: its ghost image, the outline of where it would land, and the drop. The <see cref="ChestViewModel"/> says what fits and makes the move.</summary>
public sealed partial class ChestDrag(ChestViewModel chest, Action<string> failed) : ObservableObject
{
    /// <summary>The tile being dragged, shown as a ghost image at (<see cref="GhostX"/>, <see cref="GhostY"/>); null when no drag is going on.</summary>
    [ObservableProperty] private ChestTileRow? tile;
    [ObservableProperty] private double ghostX;
    [ObservableProperty] private double ghostY;
    [ObservableProperty] private bool dropValid;
    [ObservableProperty] private bool dropVisible;
    [ObservableProperty] private double dropX;
    [ObservableProperty] private double dropY;
    [ObservableProperty] private double dropWidth;
    [ObservableProperty] private double dropHeight;

    public void Begin(ChestTileRow tile)
    {
        Tile = tile;
        tile.IsDragging = true;
    }

    /// <summary>Puts the ghost image's top-left corner at (<paramref name="x"/>, <paramref name="y"/>) in grid pixels, held inside the grid.</summary>
    public void MoveGhost(double x, double y)
    {
        GhostX = Math.Clamp(x, 0, Math.Max(0, chest.WidthPx - (Tile?.Width ?? 0)));
        GhostY = Math.Clamp(y, 0, Math.Max(0, chest.HeightPx - (Tile?.Height ?? 0)));
    }

    /// <summary>Shows the outline for the cell under the pointer, held inside the grid: gold when the tile fits there, red when it does not.</summary>
    public void Hover(int col, int row)
    {
        if (Tile is not { } tile)
        {
            return;
        }

        col = Math.Clamp(col, 0, Math.Max(0, chest.Columns - tile.Cols));
        row = Math.Clamp(row, 0, Math.Max(0, chest.GridRows - tile.Rows));
        DropX = col * ChestTileRow.Cell;
        DropY = row * ChestTileRow.Cell;
        DropWidth = tile.Width;
        DropHeight = tile.Height;
        DropValid = chest.CanDrop(tile, col, row);
        DropVisible = true;
    }

    /// <summary>Ends the drag. When <paramref name="commit"/> is set the tile moves if the outline was valid.</summary>
    public void End(bool commit)
    {
        ChestTileRow? tile = Tile;
        bool shown = DropVisible;
        bool valid = DropValid;
        int col = (int)Math.Round(DropX / ChestTileRow.Cell);
        int row = (int)Math.Round(DropY / ChestTileRow.Cell);
        Tile = null;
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
            _ = chest.TryMove(tile, col, row);
        }
        else if (col != tile.Column || row != tile.Row)
        {
            failed("The item does not fit there.");
        }
    }
}
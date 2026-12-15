
namespace Wortoles.Domain.Chests;

/// <summary>The game's placement rule (<c>st.Inventory.canPlace</c>): an item lives in its top-left cell only, but blocks the cells it covers.</summary>
public static class ChestLayout
{
    /// <param name="grid">Item uid per cell, 0 when empty.</param>
    /// <param name="sizeOf">Cells (columns, rows) occupied by the item with the given uid.</param>
    public static bool CanPlace(IReadOnlyList<int> grid, int width, int x, int y, int cols, int rows, Func<int, (int Cols, int Rows)> sizeOf)
    {
        int Cell(int i) => i >= 0 && i < grid.Count ? grid[i] : 0;

        if (x + cols > width)
        {
            return false;
        }

        for (int dx = 0; dx < cols; dx++)
        {
            for (int dy = 0; dy < rows; dy++)
            {
                int cx = x + dx;
                int cy = y + dy;
                if (Cell(cx + (cy * width)) != 0)
                {
                    return false;
                }

                if (cx > 0 && Cell(cx - 1 + (cy * width)) is int left and not 0 && sizeOf(left).Cols > 1)
                {
                    return false;
                }

                if (cy > 0 && Cell(cx + ((cy - 1) * width)) is int above and not 0 && sizeOf(above).Rows > 1)
                {
                    return false;
                }

                if (cx > 0 && cy > 0 && Cell(cx - 1 + ((cy - 1) * width)) is int diag and not 0
                    && sizeOf(diag).Cols > 1 && sizeOf(diag).Rows > 1)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
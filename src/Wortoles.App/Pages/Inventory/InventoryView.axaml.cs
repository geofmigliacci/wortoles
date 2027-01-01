using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace Wortoles.App.Pages.Inventory;

/// <summary>The Inventory page: wallet and the chest grid, where tiles are dragged to move them.</summary>
public partial class InventoryView : UserControl
{
    private const double DragThreshold = 4;

    private ChestTileRow? pressedTile;
    private Point pressedAt;
    private Point grabOffset;
    private bool dragging;
    private TopLevel? top;

    public InventoryView()
    {
        InitializeComponent();
        ChestGrid.AddHandler(PointerPressedEvent, ChestGrid_PointerPressed, RoutingStrategies.Tunnel);
        ChestGrid.AddHandler(PointerMovedEvent, ChestGrid_PointerMoved, RoutingStrategies.Bubble, handledEventsToo: true);
        ChestGrid.AddHandler(PointerReleasedEvent, ChestGrid_PointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);
        ChestGrid.PointerCaptureLost += (_, _) => EndDrag(commit: false);
    }

    private ChestViewModel? Chest => (DataContext as InventoryViewModel)?.Chest;

    // Escape cancels a drag wherever the focus is, so it is read on the window rather than on this view.
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        top = TopLevel.GetTopLevel(this);
        if (top is not null)
        {
            top.KeyDown += Window_KeyDown;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (top is not null)
        {
            top.KeyDown -= Window_KeyDown;
            top = null;
        }

        base.OnDetachedFromVisualTree(e);
    }

    // Delete removes the selected item, unless it is meant for the text of a box.
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e is { Handled: false, Key: Key.Delete, KeyModifiers: KeyModifiers.None, Source: not TextBox } && !dragging && Chest is { SelectedTile: not null } chest)
        {
            chest.DeleteSelectedCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            EndDrag(commit: false);
        }
    }

    private void ChestGrid_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (Chest is not { CanAdd: true } || !e.GetCurrentPoint(ChestGrid).Properties.IsLeftButtonPressed)
        {
            return;
        }

        pressedTile = (e.Source as Visual)?.GetSelfAndVisualAncestors().OfType<ListBoxItem>().Select(i => i.DataContext).OfType<ChestTileRow>().FirstOrDefault();
        pressedAt = e.GetPosition(ChestGrid);
        dragging = false;
    }

    private void ChestGrid_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (pressedTile is not { } tile || Chest is not { } chest)
        {
            return;
        }

        Point p = e.GetPosition(ChestGrid);
        if (!dragging)
        {
            if (Math.Abs(p.X - pressedAt.X) < DragThreshold && Math.Abs(p.Y - pressedAt.Y) < DragThreshold)
            {
                return;
            }

            dragging = true;
            grabOffset = new Point(pressedAt.X - tile.X, pressedAt.Y - tile.Y);
            e.Pointer.Capture(ChestGrid);
            chest.Drag.Begin(tile);
        }

        int col = (int)Math.Round((p.X - grabOffset.X) / ChestTileRow.Cell);
        int row = (int)Math.Round((p.Y - grabOffset.Y) / ChestTileRow.Cell);
        chest.Drag.Hover(col, row);
        chest.Drag.MoveGhost(p.X - grabOffset.X, p.Y - grabOffset.Y);
    }

    private void ChestGrid_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        bool wasDragging = dragging;
        EndDrag(commit: true); // before releasing the capture, whose loss would cancel the drag
        if (wasDragging)
        {
            e.Pointer.Capture(null);
        }
    }

    private void EndDrag(bool commit)
    {
        if (dragging)
        {
            Chest?.Drag.End(commit);
        }

        pressedTile = null;
        dragging = false;
    }
}
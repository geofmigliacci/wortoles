using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Controls;

/// <summary>A person's head in 3D, as the game would show it without a helmet, or a horse. It turns when dragged, or with the left and right arrow keys.</summary>
public partial class PortraitView : UserControl
{
    public static readonly StyledProperty<UnitLook?> LookProperty = AvaloniaProperty.Register<PortraitView, UnitLook?>(nameof(Look));
    public static readonly StyledProperty<IItemIconProvider?> IconsProperty = AvaloniaProperty.Register<PortraitView, IItemIconProvider?>(nameof(Icons));

    /// <summary>In degrees for each pixel: the face stays about under the mouse.</summary>
    private const float DragTurn = 0.75f;

    private const float KeyTurn = 15;
    private (UnitLook? Look, float Turn) drawn;
    private float turn;
    private double dragX;
    private bool isDrawing;

    public PortraitView() => InitializeComponent();

    public UnitLook? Look { get => GetValue(LookProperty); set => SetValue(LookProperty, value); }

    /// <summary>What draws it.</summary>
    public IItemIconProvider? Icons { get => GetValue(IconsProperty); set => SetValue(IconsProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LookProperty || change.Property == IconsProperty)
        {
            _ = DrawAsync();
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            dragX = e.GetPosition(this).X;
            e.Pointer.Capture(this);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured == this)
        {
            double x = e.GetPosition(this).X;
            TurnBy((float)(x - dragX) * DragTurn);
            dragX = x;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.Left or Key.Right)
        {
            TurnBy(e.Key == Key.Left ? -KeyTurn : KeyTurn);
            e.Handled = true;
        }
    }

    private void TurnBy(float degrees)
    {
        turn = MathF.IEEERemainder(turn + degrees, 360);
        _ = DrawAsync();
    }

    /// <summary>Draws it as it is now; when it changes or turns meanwhile, only the last one is drawn next.</summary>
    private async Task DrawAsync()
    {
        if (isDrawing)
        {
            return;
        }

        isDrawing = true;
        while (Icons is { } icons && Look is { } look && drawn != (look, turn))
        {
            (UnitLook, float) next = (look, turn);
            IImage? old = Picture.Source;
            Picture.Source = await icons.DrawPortraitAsync(look, turn);
            Missing.IsVisible = Picture.Source is null;
            drawn = next;
            (old as IDisposable)?.Dispose(); // one turned by hand leaves dozens a second
        }

        isDrawing = false;
    }
}
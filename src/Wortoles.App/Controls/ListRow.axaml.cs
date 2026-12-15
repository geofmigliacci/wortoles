using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Wortoles.App.Controls;

public partial class ListRow : UserControl
{
    public static readonly StyledProperty<IImage?> IconProperty = AvaloniaProperty.Register<ListRow, IImage?>(nameof(Icon));
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<ListRow, string?>(nameof(Title));
    public static readonly StyledProperty<string?> SubtitleProperty = AvaloniaProperty.Register<ListRow, string?>(nameof(Subtitle));
    public static readonly StyledProperty<string?> TrailingProperty = AvaloniaProperty.Register<ListRow, string?>(nameof(Trailing));
    public static readonly StyledProperty<bool> KeepIconSpaceProperty = AvaloniaProperty.Register<ListRow, bool>(nameof(KeepIconSpace));

    public ListRow() => InitializeComponent();

    public IImage? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Subtitle { get => GetValue(SubtitleProperty); set => SetValue(SubtitleProperty, value); }
    public string? Trailing { get => GetValue(TrailingProperty); set => SetValue(TrailingProperty, value); }

    /// <summary>Keeps the icon's place on a row without one, so that the titles of a list line up.</summary>
    public bool KeepIconSpace { get => GetValue(KeepIconSpaceProperty); set => SetValue(KeepIconSpaceProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IconProperty || change.Property == KeepIconSpaceProperty)
        {
            IconImage.IsVisible = Icon is not null || KeepIconSpace;
        }
    }
}
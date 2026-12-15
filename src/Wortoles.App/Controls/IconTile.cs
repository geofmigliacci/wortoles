using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Wortoles.App.Controls;

/// <summary>What a knowledge, recipe or skill tile holds: its icon, its name, and whatever goes under the name. Template in the theme.</summary>
public sealed class IconTile : ContentControl
{
    public static readonly StyledProperty<IImage?> IconProperty = AvaloniaProperty.Register<IconTile, IImage?>(nameof(Icon));
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<IconTile, string?>(nameof(Title));

    public IImage? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
}
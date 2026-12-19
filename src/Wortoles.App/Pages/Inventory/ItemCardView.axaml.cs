using Avalonia;
using Avalonia.Controls;

namespace Wortoles.App.Pages.Inventory;

public partial class ItemCardView : UserControl
{
    public static readonly StyledProperty<ItemDetails?> DetailsProperty = AvaloniaProperty.Register<ItemCardView, ItemDetails?>(nameof(Details));
    public static readonly StyledProperty<Control?> ActionProperty = AvaloniaProperty.Register<ItemCardView, Control?>(nameof(Action));
    public static readonly StyledProperty<Control?> FieldsProperty = AvaloniaProperty.Register<ItemCardView, Control?>(nameof(Fields));

    public ItemCardView() => InitializeComponent();

    public ItemDetails? Details { get => GetValue(DetailsProperty); set => SetValue(DetailsProperty, value); }

    /// <summary>The button beside the name.</summary>
    public Control? Action { get => GetValue(ActionProperty); set => SetValue(ActionProperty, value); }

    /// <summary>The number boxes under the stats.</summary>
    public Control? Fields { get => GetValue(FieldsProperty); set => SetValue(FieldsProperty, value); }
}
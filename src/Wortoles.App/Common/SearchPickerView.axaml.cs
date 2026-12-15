using Avalonia;
using Avalonia.Controls;

namespace Wortoles.App.Common;

public partial class SearchPickerView : UserControl
{
    public static readonly StyledProperty<double> ListHeightProperty = AvaloniaProperty.Register<SearchPickerView, double>(nameof(ListHeight), 260);
    public static readonly StyledProperty<double> DetailHeightProperty = AvaloniaProperty.Register<SearchPickerView, double>(nameof(DetailHeight), 96);
    public static readonly StyledProperty<Control?> ExtraProperty = AvaloniaProperty.Register<SearchPickerView, Control?>(nameof(Extra));

    public SearchPickerView() => InitializeComponent();

    public double ListHeight { get => GetValue(ListHeightProperty); set => SetValue(ListHeightProperty, value); }

    /// <summary>Height of the description panel under the list; fixed so the dialog does not change size as the selection changes.</summary>
    public double DetailHeight { get => GetValue(DetailHeightProperty); set => SetValue(DetailHeightProperty, value); }

    /// <summary>Fields shown under the list, bound to the same view model.</summary>
    public Control? Extra { get => GetValue(ExtraProperty); set => SetValue(ExtraProperty, value); }
}
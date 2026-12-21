using Avalonia;
using Avalonia.Controls;

namespace Wortoles.App.Common;

public partial class SearchPickerView : UserControl
{
    public static readonly StyledProperty<Control?> ExtraProperty = AvaloniaProperty.Register<SearchPickerView, Control?>(nameof(Extra));

    public SearchPickerView() => InitializeComponent();

    /// <summary>Fields shown under the list, bound to the same view model.</summary>
    public Control? Extra { get => GetValue(ExtraProperty); set => SetValue(ExtraProperty, value); }
}
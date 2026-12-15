using Avalonia;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Controls;

/// <summary>
/// An emptied <see cref="FANumberBox"/> reports NaN, which no view model can hold (they use ints) and the binding shows as a conversion error.
/// With <see cref="KeepLastValueProperty"/> on, the last number comes back instead. The theme turns it on for every number box.
/// </summary>
public static class NumberBoxGuard
{
    public static readonly AttachedProperty<bool> KeepLastValueProperty = AvaloniaProperty.RegisterAttached<FANumberBox, bool>("KeepLastValue", typeof(NumberBoxGuard));

    static NumberBoxGuard() => KeepLastValueProperty.Changed.AddClassHandler<FANumberBox>((box, e) =>
    {
        if (e.NewValue is true)
        {
            box.ValueChanged += Restore;
        }
        else
        {
            box.ValueChanged -= Restore;
        }
    });

    public static bool GetKeepLastValue(FANumberBox box) => box.GetValue(KeepLastValueProperty);

    public static void SetKeepLastValue(FANumberBox box, bool value) => box.SetValue(KeepLastValueProperty, value);

    private static void Restore(FANumberBox box, FANumberBoxValueChangedEventArgs e)
    {
        if (double.IsNaN(e.NewValue) && !double.IsNaN(e.OldValue))
        {
            box.Value = e.OldValue;
        }
    }
}
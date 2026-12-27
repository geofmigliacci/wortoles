using Avalonia;
using Avalonia.Threading;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Controls;

/// <summary>
/// An emptied <see cref="FANumberBox"/> reports NaN, which no view model can hold (they use ints) and the binding shows as a conversion error.
/// With <see cref="KeepLastValueProperty"/> on, the last number comes back instead. The theme turns it on for every number box.
/// </summary>
public static class NumberBoxGuard
{
    public static readonly AttachedProperty<bool> KeepLastValueProperty = AvaloniaProperty.RegisterAttached<FANumberBox, bool>("KeepLastValue", typeof(NumberBoxGuard));

    /// <summary>
    /// The box's Maximum, for one that changes with other choices or from one unit to the next. Set directly, a smaller one would cut the number that
    /// is still in the box and write it to the view model. So a larger one counts at once, a smaller one only after the new number has come in. Put it
    /// before Value.
    /// </summary>
    public static readonly AttachedProperty<double> LastChoiceProperty = AvaloniaProperty.RegisterAttached<FANumberBox, double>("LastChoice", typeof(NumberBoxGuard), double.NaN);

    static NumberBoxGuard()
    {
        KeepLastValueProperty.Changed.AddClassHandler<FANumberBox>((box, e) =>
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

        LastChoiceProperty.Changed.AddClassHandler<FANumberBox>((box, _) =>
        {
            box.Maximum = Math.Max(box.Maximum, OrAny(GetLastChoice(box)));
            Dispatcher.UIThread.Post(() => box.Maximum = OrAny(GetLastChoice(box)));
        });
    }

    public static bool GetKeepLastValue(FANumberBox box) => box.GetValue(KeepLastValueProperty);

    public static void SetKeepLastValue(FANumberBox box, bool value) => box.SetValue(KeepLastValueProperty, value);

    public static double GetLastChoice(FANumberBox box) => box.GetValue(LastChoiceProperty);

    public static void SetLastChoice(FANumberBox box, double value) => box.SetValue(LastChoiceProperty, value);

    /// <summary>NaN stands for no limit, as while the box has no unit.</summary>
    private static double OrAny(double value) => double.IsNaN(value) ? double.MaxValue : value;

    private static void Restore(FANumberBox box, FANumberBoxValueChangedEventArgs e)
    {
        if (double.IsNaN(e.NewValue) && !double.IsNaN(e.OldValue))
        {
            box.Value = e.OldValue;
        }
    }
}
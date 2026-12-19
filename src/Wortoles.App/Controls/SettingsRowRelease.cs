using Avalonia;
using Avalonia.Styling;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Controls;

/// <summary>
/// Lets go of the rows an <see cref="FASettingsExpander"/> drops. Their theme styles the last row with a position selector, which stays subscribed to the
/// expander after the row has left it: every reload would keep the old rows in memory.
/// </summary>
internal static class SettingsRowRelease
{
    private static readonly ControlTheme None = new(typeof(FASettingsExpanderItem));

    public static void Register() => StyledElement.ParentProperty.Changed.AddClassHandler<FASettingsExpanderItem>((row, e) =>
    {
        if (e.NewValue is null)
        {
            row.Theme = None;
        }
        else
        {
            row.ClearValue(StyledElement.ThemeProperty);
        }
    });
}
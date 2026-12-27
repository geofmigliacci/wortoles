using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The Appearance tab: the look its preview shows. What can be chosen depends on the unit.</summary>
public abstract class AppearanceSheet(IItemIconProvider? icons, Func<Action, bool> attempt) : ObservableObject
{
    public abstract UnitLook Look { get; }

    /// <summary>What draws the preview.</summary>
    public IItemIconProvider? Icons { get; } = icons;

    /// <summary>Null for a unit whose look cannot be edited.</summary>
    public static AppearanceSheet? Create(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt) =>
        unit.Look is not null ? new FighterAppearance(unit, icons, attempt)
        : unit.HorseLook is not null ? new HorseAppearance(unit, icons, attempt)
        : null;

    protected static void Show(ObservableCollection<ColorTile> tiles, IReadOnlyList<int> colors, int current, string name, Action<int> choose)
    {
        if (!tiles.Select(t => t.Color).SequenceEqual(colors))
        {
            tiles.Update([.. colors.Select((c, i) => new ColorTile(c, $"{name} {i + 1}", choose))]);
        }

        foreach (ColorTile tile in tiles)
        {
            tile.IsSelected = tile.Color == current;
        }
    }

    /// <summary>Makes one edit, then shows what the unit holds: a number past the last choice goes back to it.</summary>
    protected void Change(UnitLook look, Action edit, string? property)
    {
        if (look != Look && attempt(edit))
        {
            Refresh();
            OnPropertyChanged(string.Empty); // one choice can change the others
        }
        else
        {
            OnPropertyChanged(property);
        }
    }

    /// <summary>Shows the colours there are and the chosen ones.</summary>
    protected abstract void Refresh();
}
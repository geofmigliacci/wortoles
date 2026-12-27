using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The look of a horse: a pony only has a coat. A number is that of the game's picture, 0 for none.</summary>
public sealed class HorseAppearance : AppearanceSheet
{
    private readonly Unit unit;

    public HorseAppearance(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt) : base(icons, attempt)
    {
        this.unit = unit;
        Refresh();
    }

    public override HorseLook Look => unit.HorseLook!;

    public int Pattern
    {
        get => Look.Pattern;
        set => Change(Look.WithPattern(Clamp(value)));
    }

    public int FaceMark
    {
        get => Look.FaceMark;
        set => Change(Look with { FaceMark = Clamp(value) });
    }

    public int LegMark
    {
        get => Look.LegMark;
        set => Change(Look with { LegMark = Clamp(value) });
    }

    /// <summary>The last pattern, face mark and leg mark.</summary>
    public int MaxMark { get; } = HorseLook.Marks;

    public string PatternHeader { get; } = $"Pattern (0-{HorseLook.Marks})";
    public string FaceMarkHeader { get; } = $"Face mark (0-{HorseLook.Marks})";
    public string LegMarkHeader { get; } = $"Leg marks (0-{HorseLook.Marks})";
    public bool IsWarHorse => !Look.IsPony;
    public bool HasPattern => Look.Pattern > 0;
    public ObservableCollection<ColorTile> Coats { get; } = [];
    public ObservableCollection<ColorTile> PatternColors { get; } = [];

    protected override void Refresh()
    {
        IReadOnlyList<int> colors = Look.CoatColors;
        int Number(int color) => colors.ToList().IndexOf(color) + 1;
        Show(Coats, colors, colors[Look.Coat - 1], "Coat", c => Change(Look with { Coat = Number(c) }));
        Show(PatternColors, colors, HasPattern ? colors[Look.PatternColor - 1] : 0, "Pattern colour", c => Change(Look with { PatternColor = Number(c) }));
    }

    private static int Clamp(int number) => Math.Clamp(number, 0, HorseLook.Marks);

    private void Change(HorseLook look, [CallerMemberName] string? property = null) => Change(look, () => unit.HorseLook = look, property);
}
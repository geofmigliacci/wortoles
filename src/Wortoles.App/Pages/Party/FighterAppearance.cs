using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The look of a fighter. A style is chosen by its place in the list of those that go with the face, 0 for none.</summary>
public sealed class FighterAppearance : AppearanceSheet
{
    private readonly Unit unit;

    public FighterAppearance(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt) : base(icons, attempt)
    {
        this.unit = unit;
        Refresh();
    }

    public override Look Look => unit.Look!;

    /// <summary>0 for a man, 1 for a woman.</summary>
    public int Sex
    {
        get => Look.Woman ? 1 : 0;
        set => Change(value is 0 or 1 ? Look.WithWoman(value == 1) : Look); // -1 while the page goes to another fighter
    }

    public int Face
    {
        get => Place(Look.Faces, Look.Face) + 1;
        set => Change(Look.WithFace(At(Look.Faces, value - 1)));
    }

    public int Hair
    {
        get => Place(Look.Hairs, Look.Hair);
        set => Change(Look with { Hair = At(Look.Hairs, value) });
    }

    public int Beard
    {
        get => Place(Look.Beards, Look.Beard);
        set => Change(Look with { Beard = At(Look.Beards, value) });
    }

    public int Tattoo
    {
        get => Place(Look.Marks, Look.Tattoo);
        set => Change(Look with { Tattoo = At(Look.Marks, value) });
    }

    public int WarPaint
    {
        get => Place(Look.Marks, Look.WarPaint);
        set => Change(Look with { WarPaint = At(Look.Marks, value) });
    }

    public int FaceMaximum => Look.Faces.Count;
    public int HairMaximum => Look.Hairs.Count - 1;
    public int BeardMaximum => Look.Beards.Count - 1;
    public int TattooMaximum { get; } = Look.Marks.Count - 1;
    public int WarPaintMaximum { get; } = Look.Marks.Count - 1;
    public string FaceHeader => $"Face (1-{FaceMaximum})";
    public string HairHeader => $"Hair (0-{HairMaximum})";
    public string BeardHeader => $"Beard (0-{BeardMaximum})";
    public string TattooHeader => $"Tattoo (0-{TattooMaximum})";
    public string WarPaintHeader => $"War paint (0-{WarPaintMaximum})";
    public bool CanHaveBeard => !Look.Woman;
    public ObservableCollection<ColorTile> SkinColors { get; } = [];
    public ObservableCollection<ColorTile> HairColors { get; } = [];
    public ObservableCollection<ColorTile> TattooColors { get; } = [];
    public ObservableCollection<ColorTile> WarPaintColors { get; } = [];

    protected override void Refresh()
    {
        Show(SkinColors, Look.SkinColors, Look.SkinColor, "Skin colour", c => Change(Look with { SkinColor = c }));
        Show(HairColors, Look.HairColors, Look.HairColor, "Hair colour", c => Change(Look with { HairColor = c }));
        Show(TattooColors, Look.MarkColors, Look.TattooColor, "Tattoo colour", c => Change(Look with { TattooColor = c }));
        Show(WarPaintColors, Look.MarkColors, Look.WarPaintColor, "War paint colour", c => Change(Look with { WarPaintColor = c }));
    }

    private static int Place(IReadOnlyList<int> choices, int value) => choices.ToList().IndexOf(value);

    private static int At(IReadOnlyList<int> choices, int place) => choices[Math.Clamp(place, 0, choices.Count - 1)];

    private void Change(Look look, [CallerMemberName] string? property = null) => Change(look, () => unit.Look = look, property);
}
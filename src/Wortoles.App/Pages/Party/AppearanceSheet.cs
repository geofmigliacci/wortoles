using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The Appearance tab of a fighter. A style is chosen by its place in the list of those that go with the face, 0 for none.</summary>
public sealed class AppearanceSheet : ObservableObject
{
    private readonly Unit unit;
    private readonly Func<Action, bool> attempt;

    private AppearanceSheet(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt)
    {
        this.unit = unit;
        Icons = icons;
        this.attempt = attempt;
        Refresh();
    }

    public Look Look => unit.Look!;

    /// <summary>What draws the preview.</summary>
    public IItemIconProvider? Icons { get; }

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

    public string FaceHeader => $"Face (1-{Look.Faces.Count})";
    public string HairHeader => $"Hair (0-{Look.Hairs.Count - 1})";
    public string BeardHeader => $"Beard (0-{Look.Beards.Count - 1})";
    public string TattooHeader { get; } = $"Tattoo (0-{Look.Marks.Count - 1})";
    public string WarPaintHeader { get; } = $"War paint (0-{Look.Marks.Count - 1})";
    public bool CanHaveBeard => !Look.Woman;
    public ObservableCollection<ColorTile> SkinColors { get; } = [];
    public ObservableCollection<ColorTile> HairColors { get; } = [];
    public ObservableCollection<ColorTile> TattooColors { get; } = [];
    public ObservableCollection<ColorTile> WarPaintColors { get; } = [];

    /// <summary>Null for a unit whose look cannot be edited (an animal).</summary>
    public static AppearanceSheet? Create(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt) =>
        unit.Look is null ? null : new AppearanceSheet(unit, icons, attempt);

    private static int Place(IReadOnlyList<int> choices, int value) => choices.ToList().IndexOf(value);

    private static int At(IReadOnlyList<int> choices, int place) => choices[Math.Clamp(place, 0, choices.Count - 1)];

    private static void Show(ObservableCollection<ColorTile> tiles, IReadOnlyList<int> colors, int current, string name, Action<int> choose)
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

    /// <summary>Makes one edit, then shows what the unit holds: a number past the last style goes back to it.</summary>
    private void Change(Look look, [CallerMemberName] string? property = null)
    {
        if (look != Look && attempt(() => unit.Look = look))
        {
            Refresh();
            OnPropertyChanged(string.Empty); // a face can change the choices and the hair
        }
        else
        {
            OnPropertyChanged(property);
        }
    }

    private void Refresh()
    {
        Show(SkinColors, Look.SkinColors, Look.SkinColor, "Skin colour", c => Change(Look with { SkinColor = c }));
        Show(HairColors, Look.HairColors, Look.HairColor, "Hair colour", c => Change(Look with { HairColor = c }));
        Show(TattooColors, Look.MarkColors, Look.TattooColor, "Tattoo colour", c => Change(Look with { TattooColor = c }));
        Show(WarPaintColors, Look.MarkColors, Look.WarPaintColor, "War paint colour", c => Change(Look with { WarPaintColor = c }));
    }
}
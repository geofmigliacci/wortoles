namespace Wortoles.Domain.Units;

/// <summary>
/// The face, hair and colours of a person, with the values the save has. The choices and the way they depend on each other are those of the game's
/// character creation (<c>chars/config.json</c> and the colour pictures beside it). Colours are 0xAARRGGBB.
/// </summary>
/// <param name="Face">The number of the game's model, less one.</param>
/// <param name="Hair">The number of the game's model, less one; <see cref="Bald"/> without hair.</param>
/// <param name="Beard">The number of the game's model, less one; <see cref="Shaven"/> without one, <see cref="WomansBeard"/> for a woman.</param>
/// <param name="Tattoo">The number of the game's picture; 0 for none.</param>
/// <param name="WarPaint">The number of the game's picture; 0 for none.</param>
public sealed record Look(bool Woman, int Face, int Hair, int Beard, int Tattoo, int WarPaint, int SkinColor, int HairColor, int TattooColor, int WarPaintColor) : UnitLook
{
    public const int Bald = -1;
    public const int Shaven = -1;
    public const int WomansBeard = -2;

    private static readonly int[] MenFaces = [.. Enumerable.Range(0, 18)];

    /// <summary>The game keeps the 18th face for a character of its own (<c>CustomForbiddenFacesW</c>).</summary>
    private static readonly int[] WomenFaces = [.. Enumerable.Range(0, 20).Where(f => f != 17)];

    private static readonly int[] MenBeards = [.. Enumerable.Range(Shaven, 22)];
    private static readonly int[] AllMarks = [.. Enumerable.Range(0, 36)];

    /// <summary>For each <see cref="Palette"/>.</summary>
    private static readonly int[][] HairsByPalette =
    [
        [Bald, .. Enumerable.Range(0, 14), .. Enumerable.Range(25, 15)],
        [Bald, .. Enumerable.Range(14, 8)],
        [Bald, 1, 2, 7, 10, 11, 12, 13, 22, 23, 24],
    ];

    private static readonly int[][] SkinsByPalette =
    [
        Opaque(0xcea9a3, 0xcea090, 0xc4a69e, 0xc4ab9c, 0xccb29a, 0xb79080),
        Opaque(0xc4b8ae, 0xb4aca5, 0xbfb6b5, 0xb2aea9, 0x999892, 0x7f7a77, 0x776f70),
        Opaque(0xe5e5da, 0xccc8c4, 0xbfbcb5, 0xa5a49c, 0xece7e1, 0xf8e8e0, 0xd0cacb),
    ];

    private static readonly int[][] HairColorsByPalette =
    [
        Opaque(0xadadad, 0x857667, 0x635b53, 0x5a5d61, 0xab6642, 0x856961, 0x7d6046, 0xa18e6c, 0xc8b589),
        Opaque(0xbfb6b5, 0x635b53, 0x5a5d61, 0x7d6046, 0x333231, 0x52463b, 0x443d37),
        Opaque(0xbfb6b5, 0x635b53, 0x8f8574, 0x7d6046, 0x3a3633, 0x52463b, 0x48311d),
    ];

    private static readonly int[] AllMarkColors = Opaque(0x070707, 0x3e040a, 0x154884, 0xb1b2b6, 0x1d2d30);

    /// <summary>The set of hair styles and colours that goes with the face (<c>skinPalette</c>).</summary>
    public int Palette => Face switch
    {
        8 or 9 => 2,
        >= 10 and <= 14 => 1,
        _ => 0,
    };

    public IReadOnlyList<int> Faces => Woman ? WomenFaces : MenFaces;

    /// <summary>The hair styles that go with the face, <see cref="Bald"/> first.</summary>
    public IReadOnlyList<int> Hairs => HairsByPalette[Palette];

    /// <summary><see cref="Shaven"/> first; a woman has no choice.</summary>
    public IReadOnlyList<int> Beards => Woman ? [WomansBeard] : MenBeards;

    /// <summary>The tattoos, or the war paints, none first.</summary>
    public static IReadOnlyList<int> Marks => AllMarks;

    public IReadOnlyList<int> SkinColors => SkinsByPalette[Palette];

    /// <summary>The colours of the hair and the beard.</summary>
    public IReadOnlyList<int> HairColors => HairColorsByPalette[Palette];

    /// <summary>The colours of the tattoos and of the war paints.</summary>
    public static IReadOnlyList<int> MarkColors => AllMarkColors;

    /// <summary>Whether the game's character creation could have made it.</summary>
    public override bool IsValid => Faces.Contains(Face) && Hairs.Contains(Hair) && Beards.Contains(Beard) && Marks.Contains(Tattoo) && Marks.Contains(WarPaint)
        && SkinColors.Contains(SkinColor) && HairColors.Contains(HairColor) && MarkColors.Contains(TattooColor) && MarkColors.Contains(WarPaintColor);

    /// <summary>Another face, with the hair and colours that go with it: as in the game, a colour keeps its place in the list.</summary>
    public Look WithFace(int face)
    {
        Look next = this with { Face = face };
        return next.Palette == Palette ? next : next with
        {
            Hair = next.Hairs.Contains(Hair) ? Hair : next.Hairs[1],
            SkinColor = SamePlace(SkinColor, SkinColors, next.SkinColors),
            HairColor = SamePlace(HairColor, HairColors, next.HairColors),
        };
    }

    /// <summary>The same as a man or a woman: the numbers stay, but they are other models. A face the other does not have becomes the one before.</summary>
    public Look WithWoman(bool woman)
    {
        if (woman == Woman)
        {
            return this;
        }

        Look next = this with { Woman = woman, Beard = woman ? WomansBeard : Shaven };
        return next.WithFace(next.Faces.Last(f => f <= Face));
    }

    internal static int[] Opaque(params int[] colors) => [.. colors.Select(c => c | unchecked((int)0xff000000))];

    private static int SamePlace(int color, IReadOnlyList<int> from, IReadOnlyList<int> to) => to[Math.Clamp(from.ToList().IndexOf(color), 0, to.Count - 1)];
}
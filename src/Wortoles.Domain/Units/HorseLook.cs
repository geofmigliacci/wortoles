namespace Wortoles.Domain.Units;

/// <summary>
/// The coat of a war horse or a pony. Each value is the number of the game's picture, 0 for none. A pony only has its <paramref name="Coat"/>, from
/// pictures of its own. The mane goes with the coat.
/// </summary>
/// <param name="Pattern">Patches, spots or stripes in <paramref name="PatternColor"/>, itself one of the coats.</param>
/// <param name="FaceMark">A white mark on the head.</param>
/// <param name="LegMark">White legs.</param>
public sealed record HorseLook(bool IsPony, int Coat, int Pattern = 0, int PatternColor = 0, int FaceMark = 0, int LegMark = 0) : UnitLook
{
    /// <summary>How many patterns, face marks and leg marks there are, of each.</summary>
    public const int Marks = 8;

    /// <summary>For each picture (<c>chars/WarHorse/WarHorse1_Albedo_1K.png</c>...), about the colour the preview shows, as 0xAARRGGBB.</summary>
    private static readonly int[] WarHorseCoats = Look.Opaque(0xf8e0d5, 0x2c2124, 0x9d5737, 0x77482d, 0xa17b5b, 0x585152, 0x85807d, 0x98745e, 0x897a79, 0x4c2e25, 0x967667, 0x794f45, 0xffcb9e);

    private static readonly int[] PonyCoats = Look.Opaque(0x88817e, 0x5a3924, 0x96817b, 0x3c3838, 0x84643f, 0x925a34, 0x94695d, 0x48403c, 0x968881, 0xcec3be, 0x663924);

    /// <summary>A colour to show for each coat, the first one's first.</summary>
    public IReadOnlyList<int> CoatColors => IsPony ? PonyCoats : WarHorseCoats;

    public override bool IsValid => IsCoat(Coat) && (IsPony
        ? this == new HorseLook(true, Coat)
        : Pattern is >= 0 and <= Marks && (Pattern == 0 ? PatternColor == 0 : IsCoat(PatternColor)) && FaceMark is >= 0 and <= Marks && LegMark is >= 0 and <= Marks);

    /// <summary>Another pattern, in the colour of the one before or else in black, or in white on a black horse.</summary>
    public HorseLook WithPattern(int pattern) => this with
    {
        Pattern = pattern,
        PatternColor = pattern == 0 ? 0 : PatternColor > 0 ? PatternColor : Coat == 2 ? 1 : 2,
    };

    private bool IsCoat(int number) => number >= 1 && number <= CoatColors.Count;
}
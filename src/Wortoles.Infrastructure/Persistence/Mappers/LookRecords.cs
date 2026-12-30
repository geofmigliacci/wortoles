using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>How a person looks, as the save writes it: the unit's <c>woman</c> and its <c>skinData</c>, an object without a class whose other fields are kept.</summary>
internal static class LookRecords
{
    /// <summary>Set in a look that belongs to a story character or to scenery.</summary>
    private static readonly string[] SpecialLooks = ["clothSkin", "faceSkin", "bodySkin", "weaponPOI"];

    /// <summary>In the order <see cref="Parse"/> takes them.</summary>
    private static readonly string[] LookFields = ["face", "hair", "beard", "tattoo", "warpaint", "skinColor", "hairColor", "tattooColor", "warpaintColor", "skinPalette"];

    /// <summary>The look of a unit; null when it is no person, or one whose look the game's character creation could not have made.</summary>
    public static Look? Read(SaveContext save, ObjectRecord unit) =>
        Parse(unit) is { IsValid: true } look && CanWrite(save, unit) ? look : null;

    public static void Write(EditPlan plan, ObjectRecord o, Unit unit)
    {
        if (unit.Look is not { } look || Parse(o) is not { } old || old == look)
        {
            return;
        }

        if (old.Woman != look.Woman)
        {
            plan.Set(o.Field("woman")!, [(byte)(look.Woman ? 1 : 0)]);
        }

        if (old with { Woman = look.Woman } != look)
        {
            plan.Set(o.Field("skinData")!, Bytes(o, look));
        }
    }

    /// <summary>The <c>skinData</c> of <paramref name="unit"/>, one that <see cref="Read"/> knows, with another look.</summary>
    public static byte[] Bytes(ObjectRecord unit, Look look)
    {
        Dictionary<string, object?> fields = new(Fields(unit)!)
        {
            ["face"] = look.Face,
            ["skinPalette"] = look.Palette,
            ["hair"] = look.Hair,
            ["beard"] = look.Beard,
            ["tattoo"] = look.Tattoo,
            ["warpaint"] = look.WarPaint,
            ["skinColor"] = look.SkinColor,
            ["hairColor"] = look.HairColor,
            ["tattooColor"] = look.TattooColor,
            ["warpaintColor"] = look.WarPaintColor,
        };
        return Encode(fields)!;
    }

    /// <summary>Whether <see cref="Encode"/> gives a unit's <c>skinData</c> back as the save has it, and it belongs to no story character.</summary>
    public static bool CanWrite(SaveContext save, ObjectRecord unit) =>
        unit.Field("skinData") is { } span && Fields(unit) is { } fields && !IsSpecial(fields)
        && Encode(fields)?.AsSpan().SequenceEqual(save.Body.AsSpan(span.Start, span.End - span.Start)) == true;

    public static bool IsSpecial(IReadOnlyDictionary<string, object?> fields) => SpecialLooks.Any(k => fields.GetValueOrDefault(k) is not null);

    public static Dictionary<string, object?>? Fields(ObjectRecord unit) => unit.Field("skinData")?.Value as Dictionary<string, object?>;

    /// <summary>hxbit's form of a value whose type is not declared; null when it holds something other than numbers, texts and booleans.</summary>
    public static byte[]? Encode(Dictionary<string, object?> fields)
    {
        List<byte> bytes = [5, .. EditPlan.WInt(fields.Count)];
        foreach ((string key, object? value) in fields)
        {
            byte[]? encoded = value switch
            {
                null => [0],
                bool b => [(byte)(b ? 2 : 1)],
                int i => [3, .. EditPlan.WInt(i)],
                string s => [6, .. EditPlan.WStr(s)],
                _ => null,
            };
            if (encoded is null)
            {
                return null;
            }

            bytes.AddRange(EditPlan.WStr(key));
            bytes.AddRange(encoded);
        }

        return [.. bytes];
    }

    private static Look? Parse(ObjectRecord unit)
    {
        if (unit.Field("woman")?.Value is not bool woman || Fields(unit) is not { } fields)
        {
            return null;
        }

        int[] v = [.. LookFields.Select(k => fields.GetValueOrDefault(k)).OfType<int>()];
        if (v.Length < LookFields.Length)
        {
            return null; // an animal, or a save from 2024 or before
        }

        Look look = new(woman, v[0], v[1], v[2], v[3], v[4], v[5], v[6], v[7], v[8]);
        return look.Palette == v[9] ? look : null;
    }
}
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>The coat of a horse, as the save writes it: a war horse has fields of its own in <c>skinData</c>, a pony only the unit's <c>skinTextureIndex</c>.</summary>
internal static class HorseLookRecords
{
    /// <summary>The coat of a unit; null when it is no horse, or one with a coat the editor does not know.</summary>
    public static HorseLook? Read(SaveContext save, ObjectRecord unit, string? kind) => Parse(unit, kind) is { IsValid: true } look && (look.IsPony || LookRecords.CanWrite(save, unit)) ? look : null;

    public static void Write(EditPlan plan, ObjectRecord o, Unit unit)
    {
        if (unit.HorseLook is not { } look || Parse(o, unit.ClassId) == look)
        {
            return;
        }

        if (look.IsPony)
        {
            plan.Set(o.Field("skinTextureIndex")!, PonyBytes(look));
        }
        else
        {
            plan.Set(o.Field("skinData")!, Bytes(o, look));
        }
    }

    /// <summary>The <c>skinData</c> of <paramref name="unit"/>, a war horse that <see cref="Read"/> knows, with another coat.</summary>
    public static byte[] Bytes(ObjectRecord unit, HorseLook look)
    {
        Dictionary<string, object?> fields = new(LookRecords.Fields(unit)!) { ["coatColor"] = look.Coat };
        foreach ((string key, int value) in new[] { ("coatPattern", look.Pattern), ("patternColor", look.PatternColor), ("faceMark", look.FaceMark), ("legMark", look.LegMark) })
        {
            if (value > 0)
            {
                fields[key] = value;
            }
            else if (fields.ContainsKey(key))
            {
                fields[key] = null; // for the game the same as no field
            }
        }

        return LookRecords.Encode(fields)!;
    }

    /// <summary>A number that can be null, counted from 0.</summary>
    public static byte[] PonyBytes(HorseLook look) => [1, .. EditPlan.WInt(look.Coat - 1)];

    private static HorseLook? Parse(ObjectRecord unit, string? kind)
    {
        if (kind == "Pony")
        {
            return unit.Field("skinTextureIndex")?.Value is int index ? new HorseLook(true, index + 1) : null;
        }

        if (LookRecords.Fields(unit) is not { } fields || fields.GetValueOrDefault("coatColor") is not int coat)
        {
            return null;
        }

        int Number(string key) => fields.GetValueOrDefault(key) switch { null => 0, int n => n, _ => -1 };
        int pattern = Number("coatPattern");
        return new HorseLook(false, coat, pattern, pattern == 0 ? 0 : Number("patternColor"), Number("faceMark"), Number("legMark"));
    }
}
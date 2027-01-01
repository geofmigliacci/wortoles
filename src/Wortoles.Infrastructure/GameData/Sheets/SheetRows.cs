using System.Text.Json;

using Wortoles.Domain.GameData;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>The rows of a <c>data.cdb</c> sheet, and the values in them.</summary>
internal static class SheetRows
{
    public static IEnumerable<JsonElement> Lines(JsonDocument doc, string sheetName) =>
        doc.RootElement.GetProperty("sheets").EnumerateArray()
            .Where(s => s.GetProperty("name").GetString() == sheetName)
            .SelectMany(s => s.GetProperty("lines").EnumerateArray());

    /// <summary>The rows of a sheet by id. The game's files can repeat an id: the last row counts.</summary>
    public static Dictionary<string, JsonElement> ById(JsonDocument doc, string sheetName)
    {
        Dictionary<string, JsonElement> rows = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, sheetName))
        {
            if (Text(line, "id") is { } id)
            {
                rows[id] = line;
            }
        }

        return rows;
    }

    public static string? Text(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    public static double Num(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out JsonElement v) && v.TryGetDouble(out double d) ? d : 0;

    public static int Int(JsonElement e, string prop, int fallback) =>
        e.TryGetProperty(prop, out JsonElement v) && v.TryGetInt32(out int i) ? i : fallback;

    public static bool Flag(JsonElement e, string prop) => e.TryGetProperty(prop, out JsonElement v) && v.ValueKind == JsonValueKind.True;

    public static IconRef? Icon(JsonElement ic)
    {
        if (ic.ValueKind != JsonValueKind.Object || !ic.TryGetProperty("file", out JsonElement file) || file.GetString() is not { Length: > 0 } f || !ic.TryGetProperty("size", out JsonElement size))
        {
            return null;
        }

        int sz = size.GetInt32();
        int cols = Math.Max(1, Int(ic, "width", 1));
        int rows = Math.Max(1, Int(ic, "height", 1));
        return new IconRef(f, Int(ic, "x", 0) * sz, Int(ic, "y", 0) * sz, sz * cols, sz * rows);
    }

    public static void AddNumbers(Dictionary<string, double> into, JsonElement obj)
    {
        foreach (JsonProperty p in obj.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Number))
        {
            into[p.Name] = Math.Abs(p.Value.GetDouble());
        }
    }
}
using System.Text.Json;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the game's constants.</summary>
internal static class ConstantSheet
{
    /// <summary>The xp a unit needs to leave each level; index 0 is unused.</summary>
    public static int[] ReadLevelXp(JsonDocument doc) =>
        [.. Lines(doc, "constant").Where(l => l.TryGetProperty("id", out JsonElement id) && id.GetString() == "LevelXpValues")
            .SelectMany(l => l.GetProperty("values").EnumerateArray()).Select(v => Int(v, "value", 0))];
}
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData.Texts;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the class objectives.</summary>
internal static class GoalSheet
{
    public static Dictionary<string, Goal> Read(JsonDocument doc, IGameTexts texts)
    {
        Dictionary<string, Goal> result = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "goal"))
        {
            if (line.TryGetProperty("id", out JsonElement id) && id.GetString() is { Length: > 0 } goalId)
            {
                result[goalId] = new Goal(goalId, ReadConds(line, "validateCond"))
                {
                    Description = GoalText(GameMarkup.Clean(texts.Find("goal", goalId)?.Description ?? Text(line, "desc")), line, texts.Names),
                };
            }
        }

        return result;
    }

    private static List<GoalCond> ReadConds(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out JsonElement list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(c => new GoalCond(c.TryGetProperty("cond", out JsonElement k) ? k.GetString() ?? string.Empty : string.Empty,
                c.TryGetProperty("val", out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null, ReadConds(c, "subCond")))]
            : [];

    /// <summary>A goal's text: its tokens are paths into its own row (<c>::validateCond[0].val::</c>), and the game counts beside it how many times to do it.</summary>
    private static string? GoalText(string? text, JsonElement goal, IReadOnlyDictionary<string, string> names)
    {
        const string Count = "props.count";
        if (text is null)
        {
            return null;
        }

        string filled = Regex.Replace(text, @"::([\w.\[\]]+)(\(%\))?::", m => NumberAt(goal, m.Groups[1].Value) is { } v
            ? m.Groups[2].Success ? (v * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%" : v.ToString("0.##", CultureInfo.InvariantCulture)
            : m.Value);
        filled = GameText.Fill(filled, _ => null, names)!.TrimEnd('.');
        return NumberAt(goal, Count) is { } times and > 1 && !text.Contains(Count, StringComparison.Ordinal) ? $"{filled}, {times} times" : filled;
    }

    private static double? NumberAt(JsonElement row, string path)
    {
        JsonElement at = row;
        foreach (Match step in Regex.Matches(path, @"\w+"))
        {
            if (at.ValueKind == JsonValueKind.Array && int.TryParse(step.Value, out int index) && index < at.GetArrayLength())
            {
                at = at[index];
            }
            else if (at.ValueKind != JsonValueKind.Object || !at.TryGetProperty(step.Value, out at))
            {
                return null;
            }
        }

        return at.ValueKind == JsonValueKind.Number ? at.GetDouble() : null;
    }
}
using System.Text.Json;

using Wortoles.Domain.GameData;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the recipes and the Compendium's tabs and sections made from them.</summary>
internal static class CraftSheet
{
    /// <summary>Every row of the <c>craft</c> sheet.</summary>
    public static List<Recipe> ReadRecipes(JsonDocument doc)
    {
        static List<RecipeItem> Quantities(JsonElement line, string prop)
        {
            List<RecipeItem> list = [];
            if (line.TryGetProperty(prop, out JsonElement a) && a.ValueKind == JsonValueKind.Array)
            {
                list.AddRange(a.EnumerateArray().Where(r => r.TryGetProperty("item", out JsonElement i) && i.GetString() is { Length: > 0 })
                    .Select(r => new RecipeItem(r.GetProperty("item").GetString()!, Math.Max(1, Int(r, "qty", 1)))));
            }

            return list;
        }

        List<Recipe> result = [];
        foreach (JsonElement line in Lines(doc, "craft"))
        {
            if (!line.TryGetProperty("item", out JsonElement item) || item.GetString() is not { Length: > 0 } id
                || !line.TryGetProperty("tool", out JsonElement tool) || tool.GetString() is not { Length: > 0 } toolId)
            {
                continue;
            }

            List<string> require = [];
            if (line.TryGetProperty("props", out JsonElement pr) && pr.ValueKind == JsonValueKind.Object && pr.TryGetProperty("require", out JsonElement rq) && rq.ValueKind == JsonValueKind.Array)
            {
                require.AddRange(rq.EnumerateArray().Select(r => r.TryGetProperty("item", out JsonElement ri) ? ri.GetString() : null).OfType<string>());
            }

            string? group = line.TryGetProperty("group", out JsonElement g) && g.ValueKind == JsonValueKind.String && g.GetString() is { Length: > 0 } gs ? gs : null;
            result.Add(new Recipe(id, toolId, group, Int(line, "jobLevel", 0), Quantities(line, "recipe"), Quantities(line, "learnCost"), require));
        }

        return result;
    }

    /// <summary>The Compendium tabs: the tools of the recipes, in the game's order (Knowledge first), named after their <c>item</c> row.</summary>
    public static List<Tool> ReadTools(IReadOnlyList<Recipe> recipes, IReadOnlyDictionary<string, Item> items)
    {
        string[] first = ["Knowledge", "Workshop", "Anvil", "CookingPot", "BrewBarrel", "ApothecaryTable", "Navigation"];
        List<string> ids = [.. recipes.Select(r => r.Tool).Where(t => !t.StartsWith("Path", StringComparison.Ordinal)).Distinct()];
        return [.. ids.OrderBy(t => Array.IndexOf(first, t) is var i and >= 0 ? i : first.Length)
            .Select(t => new Tool(t, items.GetValueOrDefault(t)?.Name ?? t))];
    }

    /// <summary>The section titles of the <c>icon</c> sheet, in the game's French.</summary>
    public static Dictionary<string, string> ReadGroups(JsonDocument doc)
    {
        Dictionary<string, string> result = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "icon"))
        {
            if (line.TryGetProperty("id", out JsonElement id) && id.GetString() is { Length: > 0 } key && line.TryGetProperty("text", out JsonElement t) && t.GetString() is { Length: > 0 } text)
            {
                result[key] = text;
            }
        }

        return result;
    }
}
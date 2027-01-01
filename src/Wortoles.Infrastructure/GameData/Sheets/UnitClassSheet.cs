using System.Text.Json;

using Wortoles.Domain.GameData;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the unit classes, in the game's French.</summary>
internal static class UnitClassSheet
{
    public static Dictionary<string, UnitClass> Read(JsonDocument doc)
    {
        Dictionary<string, UnitClass> result = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "unitClass"))
        {
            if (!line.TryGetProperty("id", out JsonElement id) || id.GetString() is not { Length: > 0 } classId)
            {
                continue;
            }

            string? weapon = line.TryGetProperty("weaponTypes", out JsonElement wt) && wt.ValueKind == JsonValueKind.Array && wt.GetArrayLength() > 0 && wt[0].TryGetProperty("wp", out JsonElement wp) ? wp.GetString() : null;
            int flags = line.TryGetProperty("props", out JsonElement pr) && pr.ValueKind == JsonValueKind.Object ? Int(pr, "flags", 0) : 0;
            List<(string, int?)> list = [];
            Dictionary<string, string> requires = [];
            Dictionary<string, IReadOnlyList<string>> goalIds = [];
            if (line.TryGetProperty("baseSkills", out JsonElement bs) && bs.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement b in bs.EnumerateArray())
                {
                    if (b.TryGetProperty("skill", out JsonElement sk) && sk.GetString() is { Length: > 0 } skill)
                    {
                        list.Add((skill, b.TryGetProperty("minLevel", out JsonElement ml) && ml.ValueKind == JsonValueKind.Number ? ml.GetInt32() : null));
                        if (b.TryGetProperty("requires", out JsonElement rq) && rq.GetString() is { Length: > 0 } required)
                        {
                            requires[skill] = required;
                        }

                        if (b.TryGetProperty("goals", out JsonElement gs) && gs.ValueKind == JsonValueKind.Array)
                        {
                            goalIds[skill] = [.. gs.EnumerateArray().OrderBy(g => Int(g, "lvl", 0)).Select(g => g.TryGetProperty("goal", out JsonElement gid) ? gid.GetString() : null).OfType<string>()];
                        }
                    }
                }
            }

            string name = line.TryGetProperty("name", out JsonElement n) && n.GetString() is { Length: > 0 } nm ? nm : classId;
            result[classId] = new UnitClass(classId, name, Int(line, "tier", 0), weapon, flags, list)
            {
                Requires = requires,
                Goals = goalIds,
                BaseAttributes = ReadStats(line),
                Icon = line.TryGetProperty("icon", out JsonElement ic) ? Icon(ic) : null,
                Gear = line.TryGetProperty("equipment", out JsonElement eq) && eq.ValueKind == JsonValueKind.Array && eq.GetArrayLength() > 0
                    ? new StartingGear(Text(eq[0], "weapon"), Text(eq[0], "armor"), Text(eq[0], "leftHand"))
                    : null,
                IsTameable = pr.ValueKind == JsonValueKind.Object && pr.TryGetProperty("captureCost", out _),
                IsMount = pr.ValueKind == JsonValueKind.Object && pr.TryGetProperty("mountData", out _),
                Family = Text(pr, "parentCategory"),
                InnateTrait = Text(pr, "trait"),
                Content = Text(pr, "feature"),
            };
        }

        return result;
    }

    private static Dictionary<string, int>? ReadStats(JsonElement unitClass) =>
        unitClass.TryGetProperty("stats", out JsonElement stats) && stats.ValueKind == JsonValueKind.Array
            ? stats.EnumerateArray()
                .Where(s => s.TryGetProperty("attribute", out JsonElement a) && a.GetString() is not null)
                .ToDictionary(s => s.GetProperty("attribute").GetString()!, s => Int(s, "value", 0))
            : null;
}
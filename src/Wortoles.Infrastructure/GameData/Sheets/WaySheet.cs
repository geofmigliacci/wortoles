using System.Globalization;
using System.Text.Json;

using Wortoles.Domain.GameData;
using Wortoles.Domain.Ways;
using Wortoles.Infrastructure.GameData.Texts;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the Ways, in the game's French.</summary>
internal static class WaySheet
{
    /// <summary>The four Ways with their challenges (<c>counter</c>), knowledge (<c>craft</c>) and level rewards (<c>constant</c>/<c>bonus</c>). Texts are the game's French.</summary>
    public static List<Way> Read(JsonDocument doc, IReadOnlyDictionary<string, Item> items)
    {
        Dictionary<string, JsonElement> icons = ById(doc, "icon");
        Dictionary<string, JsonElement> constants = ById(doc, "constant");
        Dictionary<string, JsonElement> bonuses = [];
        foreach (JsonElement l in Lines(doc, "bonus"))
        {
            if (l.TryGetProperty("id", out JsonElement i) && i.GetString() is { } b)
            {
                bonuses[b] = l;
            }
        }

        List<JsonElement> counters = [.. Lines(doc, "counter")];
        List<JsonElement> crafts = [.. Lines(doc, "craft")];
        List<Way> result = [];
        foreach (string way in WayRules.Ids)
        {
            JsonElement ic = icons.GetValueOrDefault(way);
            IconRef? icon = ic.ValueKind == JsonValueKind.Object && ic.TryGetProperty("icon", out JsonElement ico) ? Icon(ico) : null;
            string name = ic.ValueKind == JsonValueKind.Object && ic.TryGetProperty("text", out JsonElement t) ? t.GetString() ?? way : way;
            string? desc = ic.ValueKind == JsonValueKind.Object && ic.TryGetProperty("desc", out JsonElement d) ? GameMarkup.Clean(d.GetString()) : null;

            List<Challenge> challenges = [];
            foreach (JsonElement c in counters)
            {
                if (c.TryGetProperty("path", out JsonElement p) && p.GetString() == way && c.TryGetProperty("id", out JsonElement id) && id.GetString() is { } cid)
                {
                    JsonElement cp = c.TryGetProperty("props", out JsonElement cpp) && cpp.ValueKind == JsonValueKind.Object ? cpp : default;
                    int target = cp.ValueKind == JsonValueKind.Object ? Int(cp, "value", 0) : 0;
                    bool steps = cp.ValueKind == JsonValueKind.Object && (cp.TryGetProperty("thresholdXp", out _) || cp.TryGetProperty("incrementation", out _));
                    string? cdesc = c.TryGetProperty("desc", out JsonElement cd) ? GameMarkup.Clean(cd.GetString()) : null;
                    challenges.Add(new Challenge(cid, Math.Max(1, Int(c, "pathXP", 1)), c.TryGetProperty("name", out JsonElement cn) && cn.GetString() is { Length: > 0 } nm ? nm : cid,
                        cdesc?.Replace("::value::", target.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal), target, steps));
                }
            }

            List<Knowledge> knowledge = [];
            foreach (JsonElement c in crafts)
            {
                if (c.TryGetProperty("tool", out JsonElement tool) && tool.GetString() == way + "Knowledge" && c.TryGetProperty("item", out JsonElement it) && it.GetString() is { } kid)
                {
                    List<string> req = [];
                    if (c.TryGetProperty("props", out JsonElement pr) && pr.ValueKind == JsonValueKind.Object && pr.TryGetProperty("require", out JsonElement rq) && rq.ValueKind == JsonValueKind.Array)
                    {
                        req.AddRange(rq.EnumerateArray().Select(r => r.TryGetProperty("item", out JsonElement ri) ? ri.GetString() : null).OfType<string>());
                    }

                    Item? item = items.GetValueOrDefault(kid);
                    knowledge.Add(new Knowledge(kid, item?.Name ?? kid, item?.Description, item?.Icon, req));
                }
            }

            List<WayReward> rewards = [];
            if (constants.TryGetValue(way, out JsonElement co) && co.TryGetProperty("props", out JsonElement cps) && cps.TryGetProperty("bonuses", out JsonElement lv) && lv.ValueKind == JsonValueKind.Array)
            {
                int level = 1;
                foreach (JsonElement b in lv.EnumerateArray())
                {
                    level++;
                    string? bonusId = b.TryGetProperty("bonus", out JsonElement bi) ? bi.GetString() : null;
                    if (bonusId is null)
                    {
                        continue;
                    }

                    string? title = b.TryGetProperty("title", out JsonElement ti) ? ti.GetString() : null;
                    string? text = bonuses.TryGetValue(bonusId, out JsonElement be) && be.TryGetProperty("desc", out JsonElement bd) ? GameMarkup.Clean(bd.GetString()) : null;
                    double? rv = b.TryGetProperty("value", out JsonElement bv) && bv.ValueKind == JsonValueKind.Number ? bv.GetDouble() : null;
                    rewards.Add(new WayReward(level, title, text, bonusId, rv));
                }
            }

            result.Add(new Way(way, name, desc, icon, challenges, knowledge, rewards));
        }

        return result;
    }
}
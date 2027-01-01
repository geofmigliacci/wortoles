using System.Text.Json;

using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData.Texts;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the traits, in the game's French.</summary>
internal static class TraitSheet
{
    /// <summary>The bit of a trait's <c>gen</c> that keeps it for war horses.</summary>
    private const int HorseOnly = 1 << 7;

    public static Dictionary<string, Trait> Read(JsonDocument doc)
    {
        Dictionary<string, Trait> result = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "trait"))
        {
            if (!line.TryGetProperty("id", out JsonElement id) || id.GetString() is not { Length: > 0 } traitId)
            {
                continue;
            }

            JsonElement props = line.TryGetProperty("props", out JsonElement p) && p.ValueKind == JsonValueKind.Object ? p : default;
            bool leveled = props.ValueKind == JsonValueKind.Object && props.TryGetProperty("hasLevel", out JsonElement hl) && hl.ValueKind == JsonValueKind.True;
            int levels = leveled && props.TryGetProperty("levels", out JsonElement lv) && lv.ValueKind == JsonValueKind.Array ? lv.GetArrayLength() : 0;
            // The game data has no list of professions: each one's first level gives an ...Apprentice bonus (AlchimistApprentice for the Alchemist).
            bool job = leveled && props.TryGetProperty("levels", out JsonElement jl) && jl.ValueKind == JsonValueKind.Array && jl.GetArrayLength() > 0
                && jl[0].TryGetProperty("bonus", out JsonElement jb) && jb.GetString()?.EndsWith("Apprentice", StringComparison.Ordinal) == true;
            bool removable = props.ValueKind == JsonValueKind.Object && props.TryGetProperty("isRemovable", out JsonElement rm) && rm.ValueKind == JsonValueKind.True;
            List<string> conflicts = [];
            if (props.ValueKind == JsonValueKind.Object && props.TryGetProperty("cantBeWith", out JsonElement cb) && cb.ValueKind == JsonValueKind.Array)
            {
                conflicts.AddRange(cb.EnumerateArray().Select(c => c.TryGetProperty("kind", out JsonElement k) ? k.GetString() : null).OfType<string>());
            }

            string name = line.TryGetProperty("name", out JsonElement n) && n.GetString() is { Length: > 0 } s ? s : traitId;
            string? desc = line.TryGetProperty("desc", out JsonElement d) ? GameMarkup.Clean(d.GetString()) : null;
            Dictionary<string, double> vars = [];
            List<Dictionary<string, double>> byLevel = [];
            int firstLevel = 1;
            if (props.ValueKind == JsonValueKind.Object)
            {
                if (props.TryGetProperty("vars", out JsonElement pv) && pv.ValueKind == JsonValueKind.Object)
                {
                    AddNumbers(vars, pv);
                }

                if (props.TryGetProperty("value", out JsonElement val) && val.ValueKind == JsonValueKind.Number)
                {
                    vars["value"] = Math.Abs(val.GetDouble());
                }

                JsonElement[] attrs = props.TryGetProperty("attributes", out JsonElement at) && at.ValueKind == JsonValueKind.Array ? [.. at.EnumerateArray()] : [];
                JsonElement firstFlat = attrs.FirstOrDefault(a => !a.TryGetProperty("level", out _));
                if (!vars.ContainsKey("value") && firstFlat.ValueKind == JsonValueKind.Object && firstFlat.TryGetProperty("value", out JsonElement av) && av.ValueKind == JsonValueKind.Number)
                {
                    vars["value"] = Math.Abs(av.GetDouble());
                }

                if (!vars.ContainsKey("value") && props.TryGetProperty("happiness", out JsonElement hap) && hap.ValueKind == JsonValueKind.Number)
                {
                    vars["value"] = Math.Abs(hap.GetDouble());
                }

                if (!vars.ContainsKey("value") && props.TryGetProperty("contentBonuses", out JsonElement cbs) && cbs.ValueKind == JsonValueKind.Array && cbs.GetArrayLength() > 0
                    && cbs[0].TryGetProperty("value", out JsonElement cbv) && cbv.ValueKind == JsonValueKind.Number)
                {
                    vars["value"] = Math.Abs(cbv.GetDouble());
                }

                JsonElement[] lvArr = props.TryGetProperty("levels", out JsonElement lvs) && lvs.ValueKind == JsonValueKind.Array ? [.. lvs.EnumerateArray()] : [];
                foreach (JsonElement a in attrs.Where(a => !a.TryGetProperty("level", out _) && a.TryGetProperty("kind", out _) && a.TryGetProperty("value", out JsonElement v) && v.ValueKind == JsonValueKind.Number))
                {
                    vars["attr:" + a.GetProperty("kind").GetString()] = a.GetProperty("value").GetDouble();
                }

                int count = Math.Max(lvArr.Length, attrs.Select(a => a.TryGetProperty("level", out JsonElement al) && al.ValueKind == JsonValueKind.Number ? al.GetInt32() + 1 : 0).DefaultIfEmpty(0).Max());
                for (int i = 0; i < count; i++)
                {
                    Dictionary<string, double> one = [];
                    foreach (JsonElement a in attrs.Where(a => a.TryGetProperty("level", out JsonElement al) && al.ValueKind == JsonValueKind.Number && al.GetInt32() == i && a.TryGetProperty("value", out JsonElement av2) && av2.ValueKind == JsonValueKind.Number))
                    {
                        double raw = a.GetProperty("value").GetDouble();
                        one["attr:" + a.GetProperty("kind").GetString()] = raw;
                        if (!vars.ContainsKey("value"))
                        {
                            one.TryAdd("value", Math.Abs(raw));
                        }
                    }

                    if (i < lvArr.Length)
                    {
                        if (lvArr[i].TryGetProperty("value", out JsonElement lval) && lval.ValueKind == JsonValueKind.Number)
                        {
                            one["value"] = Math.Abs(lval.GetDouble());
                        }

                        if (lvArr[i].TryGetProperty("vars", out JsonElement lvars) && lvars.ValueKind == JsonValueKind.Object)
                        {
                            AddNumbers(one, lvars);
                        }
                    }

                    byLevel.Add(one);
                }

                // A war horse's trait has levels without hasLevel, and counts them from 0.
                if (!leveled && count > 1)
                {
                    firstLevel = 0;
                    levels = count - 1;
                }
            }

            result[traitId] = new Trait(traitId, name, desc, levels, removable, conflicts, vars.Count > 0 ? vars : null, byLevel.Any(l => l.Count > 0) ? byLevel : null, job, firstLevel, (Int(line, "gen", 0) & HorseOnly) != 0);
        }

        return result;
    }
}
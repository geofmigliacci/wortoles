using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData.Texts;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the skills, with the statuses their notes explain.</summary>
internal static class SkillSheet
{
    public static Dictionary<string, Skill> Read(JsonDocument doc)
    {
        Dictionary<string, Skill> result = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "skill"))
        {
            if (!line.TryGetProperty("id", out JsonElement id) || id.GetString() is not { Length: > 0 } skillId)
            {
                continue;
            }

            Dictionary<string, double> vars = [];
            if (line.TryGetProperty("props", out JsonElement pr) && pr.ValueKind == JsonValueKind.Object && pr.TryGetProperty("vars", out JsonElement v) && v.ValueKind == JsonValueKind.Object)
            {
                AddNumbers(vars, v);
            }

            if (pr.ValueKind == JsonValueKind.Object)
            {
                AddAttributes(vars, pr);
                foreach (JsonElement bonus in pr.TryGetProperty("bonuses", out JsonElement bonuses) && bonuses.ValueKind == JsonValueKind.Array ? bonuses.EnumerateArray().ToList() : [])
                {
                    if (Text(bonus, "bonus") is { } bonusId)
                    {
                        vars.TryAdd(bonusId, Num(bonus, "value"));
                    }
                }
            }

            if (line.TryGetProperty("range", out JsonElement range) && range.ValueKind == JsonValueKind.Object)
            {
                vars["DIST"] = Num(range, "baseDistance");
                vars["RADIUS"] = Num(range, "radius");
            }

            string name = line.TryGetProperty("name", out JsonElement n) && n.GetString() is { Length: > 0 } nm ? nm : skillId;
            string? desc = line.TryGetProperty("desc", out JsonElement d) ? GameMarkup.Clean(d.GetString()) : null;
            IconRef? icon = line.TryGetProperty("icon", out JsonElement ic) ? Icon(ic) : null;
            int maxLevel = line.TryGetProperty("levels", out JsonElement lv) && lv.ValueKind == JsonValueKind.Array ? 1 + lv.GetArrayLength() : 1;
            result[skillId] = new Skill(skillId, name, desc, icon, vars.Count > 0 ? vars : null, maxLevel);
        }

        return result;
    }

    /// <summary>Fills in each skill's damage and the effects the game explains next to it.</summary>
    public static void AddNotes(Dictionary<string, Skill> skills, JsonDocument doc, IGameTexts texts)
    {
        Dictionary<string, Dictionary<string, double>> numbers = new(StringComparer.Ordinal);
        Dictionary<string, IconRef?> icons = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "status"))
        {
            if (Text(line, "id") is { } id && line.TryGetProperty("props", out JsonElement props) && props.ValueKind == JsonValueKind.Object)
            {
                AddNumbers(numbers[id] = [], props);
                AddAttributes(numbers[id], line);
                icons[id] = line.TryGetProperty("icon", out JsonElement icon) ? Icon(icon) : null;
            }
        }

        SkillNote? Note(GameTextEntry? e) => e is not null && GameMarkup.Clean(e.Name ?? e.Text) is { } name && GameMarkup.Clean(e.Description) is { } desc
            ? new SkillNote(GameText.Fill(name, _ => null, texts.Names)!, GameText.PlainText(GameText.Fill(desc, GameText.NumbersOf(numbers.GetValueOrDefault(e.Id)), texts.Names))!, icons.GetValueOrDefault(e.Id))
            : null;
        SkillNote? vigilance = Note(texts.Find("icon", "Vigilance"));

        // The game leaves out some of the statuses its oils name (Fury, Burning): theirs are read from the text too.
        HashSet<string> oils = [.. Lines(doc, "item").Where(l => Text(l, "type") == "Oil" && l.TryGetProperty("props", out _)).Select(l => Text(l.GetProperty("props"), "passiveSkill")).OfType<string>()];

        foreach (JsonElement line in Lines(doc, "skill"))
        {
            if (Text(line, "id") is not { } id || !skills.TryGetValue(id, out Skill? skill))
            {
                continue;
            }

            List<SkillNote?> notes = [];
            string? attribute = null;
            if (line.TryGetProperty("props", out JsonElement props) && props.ValueKind == JsonValueKind.Object)
            {
                attribute = Int(props, "dmgAttribute", -1) switch { 0 => "Strength ", 1 => "Dexterity ", _ => null };
                notes.Add(Flag(props, "needDisengaged") ? vigilance : null);
                if (props.TryGetProperty("tooltipStatus", out JsonElement shown) && shown.ValueKind == JsonValueKind.Array)
                {
                    notes.AddRange(shown.EnumerateArray().Select(s => Note(texts.Find("status", Text(s, "st") ?? string.Empty))));
                }
            }

            string named = oils.Contains(id) ? texts.Find("skill", id)?.Description ?? string.Empty : string.Empty;
            notes.AddRange(Regex.Matches(named, @"\[(\w+)\]").Select(m => m.Groups[1].Value)
                .Where(s => icons.GetValueOrDefault(s) is not null).Select(s => Note(texts.Find("status", s))));

            double min = Num(line, "minDmg") * 10;
            double max = Num(line, "maxDmg") * 10;
            string? damage = min <= 0 ? null : string.Create(CultureInfo.InvariantCulture, $"{min:0.#}{(max > min ? $"-{max:0.#}" : string.Empty)}% {attribute}damage");
            skills[id] = skill with
            {
                Description = damage is null ? skill.Description : skill.Description?.Replace("[DMG]", damage, StringComparison.Ordinal),
                Notes = [.. notes.OfType<SkillNote>().Distinct()],
            };
        }
    }

    /// <summary>The attribute changes a text calls <c>[ATTR_0]</c>, <c>[ATTR_1]</c>... (<c>[ATTR]</c> is the first). The text itself says whether they go up or down.</summary>
    private static void AddAttributes(Dictionary<string, double> numbers, JsonElement row)
    {
        if (!row.TryGetProperty("attributes", out JsonElement attributes) || attributes.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach ((int i, JsonElement attribute) in attributes.EnumerateArray().Index())
        {
            double value = Math.Abs(Num(attribute, "value"));
            numbers[$"ATTR_{i}"] = value;
            numbers[$"ATTR_{i}_stack"] = value; // what one application gives
            numbers.TryAdd("ATTR", value);
        }
    }
}
using System.Text.Json;

using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData.Texts;

using static Wortoles.Infrastructure.GameData.Sheets.SheetRows;

namespace Wortoles.Infrastructure.GameData.Sheets;

/// <summary>Reads the items, with what the <c>itemType</c> and <c>attribute</c> sheets say about them.</summary>
internal static class ItemSheet
{
    public static Dictionary<string, Item> Read(JsonDocument doc)
    {
        Dictionary<string, Item> result = new(StringComparer.Ordinal);
        Dictionary<string, (string? Parent, string? Default)> types = new(StringComparer.Ordinal);
        foreach (JsonElement sheet in doc.RootElement.GetProperty("sheets").EnumerateArray())
        {
            string? sheetName = sheet.GetProperty("name").GetString();
            if (sheetName == "itemType")
            {
                foreach (JsonElement line in sheet.GetProperty("lines").EnumerateArray())
                {
                    if (line.TryGetProperty("id", out JsonElement id) && id.GetString() is { Length: > 0 } typeId)
                    {
                        string? parent = line.TryGetProperty("parentType", out JsonElement p) ? p.GetString() : null;
                        string? def = line.TryGetProperty("props", out JsonElement props) && props.ValueKind == JsonValueKind.Object
                            && props.TryGetProperty("baseBonusDefault", out JsonElement d) ? d.GetString() : null;
                        types[typeId] = (parent, def);
                    }
                }
            }
            else if (sheetName == "item")
            {
                foreach (JsonElement line in sheet.GetProperty("lines").EnumerateArray())
                {
                    if (line.TryGetProperty("id", out JsonElement id) && id.GetString() is { Length: > 0 } kind)
                    {
                        result[kind] = ReadItem(kind, line);
                    }
                }
            }
        }

        // The stats of the type's base item come first: the item's own replace them, see GearRules.Stats.
        foreach (Item item in result.Values.ToList())
        {
            string? typeId = item.Type;
            for (int depth = 0; typeId is not null && depth < 10 && types.TryGetValue(typeId, out (string? Parent, string? Default) t); depth++)
            {
                if (t.Default is not null && result.TryGetValue(t.Default, out Item? basis) && basis.Stats is { Count: > 0 })
                {
                    result[item.Kind] = item.Kind == t.Default ? item : item with { Stats = [.. basis.Stats, .. item.Stats ?? []] };
                    break;
                }

                typeId = t.Parent;
            }
        }

        return result;
    }

    /// <summary>Gives every item what other sheets say about it: the names of its type and stats, and its skill.</summary>
    public static void Describe(Dictionary<string, Item> items, IReadOnlyDictionary<string, Skill> skills, JsonDocument doc, IGameTexts texts)
    {
        Dictionary<string, string> types = ById(doc, "itemType").Where(l => Text(l.Value, "name") is not null)
            .ToDictionary(l => l.Key, l => Text(l.Value, "name")!, StringComparer.Ordinal);
        foreach (GameTextEntry e in texts.Sheet("itemType"))
        {
            if (GameMarkup.Clean(e.Name) is { } name)
            {
                types[e.Id] = name;
            }
        }

        Dictionary<string, JsonElement> attributes = ById(doc, "attribute");
        ItemStat Describe(ItemStat stat) => !attributes.TryGetValue(stat.Attribute, out JsonElement a) ? stat : stat with
        {
            Name = texts.Names.GetValueOrDefault(stat.Attribute) ?? Text(a, "name"),
            IsPercent = stat.IsPercent || Flag(a, "isPercent"),
            IsFixed = Flag(a, "noScaling"),
        };

        Dictionary<string, double> values = ById(doc, "item").Where(l => l.Value.TryGetProperty("props", out JsonElement p) && p.ValueKind == JsonValueKind.Object)
            .ToDictionary(l => l.Key, l => Num(l.Value.GetProperty("props"), "value"), StringComparer.Ordinal);
        foreach (Item item in items.Values.ToList())
        {
            items[item.Kind] = item with
            {
                Description = GameText.PlainText(GameText.Fill(item.Description, k => k == "value" && values.GetValueOrDefault(item.Kind) is > 0 and double v ? v : null, texts.Names)),
                Stats = [.. (item.Stats ?? []).Select(Describe)],
                TypeName = item.TypeName is null ? null : types.GetValueOrDefault(item.TypeName),
                Skill = item.SkillId is null ? null : skills.GetValueOrDefault(item.SkillId),
            };
        }
    }

    /// <summary>Most recipe items have no name of their own, only the item they teach (<c>props.refItem</c>): they are named after it, once names are translated.</summary>
    public static void NameRecipes(Dictionary<string, Item> items, JsonDocument doc)
    {
        foreach (JsonElement line in Lines(doc, "item"))
        {
            if (line.TryGetProperty("id", out JsonElement id) && id.GetString() is { } kind
                && items.TryGetValue(kind, out Item? recipe) && recipe.Type == "Recipe" && recipe.Name == kind
                && line.TryGetProperty("props", out JsonElement props) && props.ValueKind == JsonValueKind.Object
                && props.TryGetProperty("refItem", out JsonElement taught) && taught.GetString() is { } target
                && items.TryGetValue(target, out Item? item))
            {
                items[kind] = recipe with { Name = $"Recipe: {item.Name}" };
            }
        }
    }

    private static Item ReadItem(string kind, JsonElement line)
    {
        string name = line.TryGetProperty("name", out JsonElement n) && n.GetString() is { Length: > 0 } s ? s : kind;
        string? type = line.TryGetProperty("type", out JsonElement t) ? t.GetString() : null;
        string? desc = line.TryGetProperty("desc", out JsonElement ds) ? GameMarkup.Clean(ds.GetString()) : null;
        IconRef? icon = null;
        int cols = 1;
        int rows = 1;
        if (line.TryGetProperty("icon", out JsonElement ic) && ic.ValueKind == JsonValueKind.Object
            && ic.TryGetProperty("file", out JsonElement file) && file.GetString() is { Length: > 0 } f
            && ic.TryGetProperty("size", out JsonElement size))
        {
            int sz = size.GetInt32();
            cols = Math.Max(1, Int(ic, "width", 1));
            rows = Math.Max(1, Int(ic, "height", 1));
            icon = new IconRef(f, Int(ic, "x", 0) * sz, Int(ic, "y", 0) * sz, sz * cols, sz * rows);
        }

        List<ItemStat> stats = [];
        if (line.TryGetProperty("baseBonus", out JsonElement bonus) && bonus.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement b in bonus.EnumerateArray())
            {
                if (b.TryGetProperty("attribute", out JsonElement a) && a.GetString() is { Length: > 0 } attr)
                {
                    stats.Add(new ItemStat(attr, Num(b, "value"), Num(b, "upValue")) { IsPercent = Flag(b, "isPercentage"), MinQuality = Int(b, "quality", 0) });
                }
            }
        }

        JsonElement props = line.TryGetProperty("props", out JsonElement p) && p.ValueKind == JsonValueKind.Object ? p : line;
        string? status = type == "Injection" && props.TryGetProperty("specialStatus", out JsonElement st) && st.ValueKind == JsonValueKind.Array && st.GetArrayLength() > 0 ? Text(st[0], "inf") : null;
        return new Item(kind, name, type, icon, cols == 2 ? 2 : 1, rows == 2 ? 2 : 1, desc, stats, Int(line, "rarity", 0))
        {
            Weight = Num(line, "weight"),
            Price = Num(line, "price"),
            RequireLevel = Int(props, "requireLevel", 0),
            IsUpgradable = (Int(props, "flags", 0) & 128) != 0,
            TypeName = Text(props, "displayType") ?? type, // named by DescribeItems
            SkillId = Text(props, "skill") ?? Text(props, "passiveSkill") ?? status,
            LeavesStatus = status is not null,
            ForClasses = props.TryGetProperty("refUnitClass", out JsonElement rc) && rc.ValueKind == JsonValueKind.Array ? [.. rc.EnumerateArray().Select(c => Text(c, "unitClass")).OfType<string>()] : [],
        };
    }
}
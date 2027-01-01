using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Ways;
using Wortoles.Infrastructure.Pak;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure.GameData;

public sealed class GameDataService(ISaveLocator locator) : IGameData
{
    private static readonly Dictionary<string, string> IconWords = new(StringComparer.Ordinal)
    {
        ["ap"] = "Valour Points",
        ["apt"] = "Temporary Valour Points",
        ["happy"] = "Happiness",
        ["food"] = "food",
        ["gold"] = "Krowns",
        ["TavernPrestige"] = "Prestige",
    };

    private static readonly string[] WayIds = WayRules.Ids;
    private readonly object gate = new();
    private PakArchive? res;
    private PakArchive? assets;
    private Task<GameCatalog?>? load;

    /// <summary>Read once; a load that found no game is tried again, since the user can choose the game's folder meanwhile.</summary>
    public Task<GameCatalog?> LoadAsync()
    {
        if (load is { IsCompletedSuccessfully: true, Result: null })
        {
            load = null;
        }

        return load ??= Task.Run(Load);
    }

    public byte[]? ReadAtlas(string file)
    {
        lock (gate)
        {
            if (assets?.Contains(file) == true)
            {
                return assets.Read(file);
            }

            return res?.Contains(file) == true ? res.Read(file) : null;
        }
    }

    internal static Dictionary<string, Item> ParseItems(byte[] cdb)
    {
        using JsonDocument doc = JsonDocument.Parse(cdb);
        return ParseItems(doc);
    }

    internal static Dictionary<string, Trait> ParseTraits(JsonDocument doc)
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
            string? desc = line.TryGetProperty("desc", out JsonElement d) ? Clean(d.GetString()) : null;
            Dictionary<string, double> vars = [];
            List<Dictionary<string, double>> byLevel = [];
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
            }

            result[traitId] = new Trait(traitId, name, desc, levels, removable, conflicts, vars.Count > 0 ? vars : null, byLevel.Any(l => l.Count > 0) ? byLevel : null, job);
        }

        return result;
    }

    internal static Dictionary<string, UnitClass> ParseUnitClasses(JsonDocument doc)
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
                Icon = line.TryGetProperty("icon", out JsonElement ic) ? ParseIcon(ic) : null,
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

    internal static Dictionary<string, Goal> ParseGoals(JsonDocument doc, XDocument? xml)
    {
        Dictionary<string, Goal> result = new(StringComparer.Ordinal);
        Dictionary<string, string> names = xml is null ? [] : Names(xml);
        Dictionary<string, string?> english = ById(xml, "goal").ToDictionary(e => e.Key, e => e.Value.Element("desc")?.Value, StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "goal"))
        {
            if (line.TryGetProperty("id", out JsonElement id) && id.GetString() is { Length: > 0 } goalId)
            {
                result[goalId] = new Goal(goalId, ReadConds(line, "validateCond"))
                {
                    Description = GoalText(Clean(english.GetValueOrDefault(goalId) ?? Text(line, "desc")), line, names),
                };
            }
        }

        return result;
    }

    internal static Dictionary<string, Skill> ParseSkills(JsonDocument doc)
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
            string? desc = line.TryGetProperty("desc", out JsonElement d) ? Clean(d.GetString()) : null;
            IconRef? icon = line.TryGetProperty("icon", out JsonElement ic) ? ParseIcon(ic) : null;
            int maxLevel = line.TryGetProperty("levels", out JsonElement lv) && lv.ValueKind == JsonValueKind.Array ? 1 + lv.GetArrayLength() : 1;
            result[skillId] = new Skill(skillId, name, desc, icon, vars.Count > 0 ? vars : null, maxLevel);
        }

        return result;
    }

    /// <summary>English class and skill names and skill texts (markers and numbers filled); cosmetic, failures are ignored.</summary>
    internal static void ApplyEnglishSkills(Dictionary<string, UnitClass> classes, Dictionary<string, Skill> skills, JsonDocument doc, XDocument? xml)
    {
        if (xml is null)
        {
            return;
        }

        try
        {
            Dictionary<string, string> names = Names(xml);
            foreach (XElement e in xml.Descendants("sheet").FirstOrDefault(x => (string?)x.Attribute("name") == "unitClass")?.Elements() ?? [])
            {
                if (classes.TryGetValue(e.Name.LocalName, out UnitClass? c) && Clean(e.Element("name")?.Value) is { } cn)
                {
                    classes[c.Id] = c with { Name = cn };
                }
            }

            foreach (XElement e in xml.Descendants("sheet").FirstOrDefault(x => (string?)x.Attribute("name") == "skill")?.Elements() ?? [])
            {
                if (skills.TryGetValue(e.Name.LocalName, out Skill? sk))
                {
                    string? desc = Clean(TextWithBreaks(e.Element("desc"))) ?? sk.Description;
                    skills[sk.Id] = sk with { Name = GameText.Fill(Clean(e.Element("name")?.Value), _ => null, names) ?? sk.Name, Description = GameText.Fill(desc, GameText.NumbersOf(sk.Vars), names) };
                }
            }

            AddSkillNotes(skills, doc, xml, names);
        }
        catch (Exception e) when (e is XmlException or IOException)
        {
        }
    }

    /// <summary>Gives every item what other sheets say about it: the names of its type and stats, and its skill.</summary>
    internal static void DescribeItems(Dictionary<string, Item> items, IReadOnlyDictionary<string, Skill> skills, JsonDocument doc, XDocument? xml)
    {
        Dictionary<string, string> english = xml is null ? [] : Names(xml);
        Dictionary<string, string> types = ById(doc, "itemType").Where(l => Text(l.Value, "name") is not null)
            .ToDictionary(l => l.Key, l => Text(l.Value, "name")!, StringComparer.Ordinal);
        foreach (XElement e in Sheet(xml, "itemType"))
        {
            if (Clean(e.Element("name")?.Value) is { } name)
            {
                types[e.Name.LocalName] = name;
            }
        }

        Dictionary<string, JsonElement> attributes = ById(doc, "attribute");
        ItemStat Describe(ItemStat stat) => !attributes.TryGetValue(stat.Attribute, out JsonElement a) ? stat : stat with
        {
            Name = english.GetValueOrDefault(stat.Attribute) ?? Text(a, "name"),
            IsPercent = stat.IsPercent || Flag(a, "isPercent"),
            IsFixed = Flag(a, "noScaling"),
        };

        Dictionary<string, double> values = ById(doc, "item").Where(l => l.Value.TryGetProperty("props", out JsonElement p) && p.ValueKind == JsonValueKind.Object)
            .ToDictionary(l => l.Key, l => Num(l.Value.GetProperty("props"), "value"), StringComparer.Ordinal);
        foreach (Item item in items.Values.ToList())
        {
            items[item.Kind] = item with
            {
                Description = GameText.PlainText(GameText.Fill(item.Description, k => k == "value" && values.GetValueOrDefault(item.Kind) is > 0 and double v ? v : null, english)),
                Stats = [.. (item.Stats ?? []).Select(Describe)],
                TypeName = item.TypeName is null ? null : types.GetValueOrDefault(item.TypeName),
                Skill = item.SkillId is null ? null : skills.GetValueOrDefault(item.SkillId),
            };
        }
    }

    internal static int[] ParseLevelXp(JsonDocument doc) =>
        [.. Lines(doc, "constant").Where(l => l.TryGetProperty("id", out JsonElement id) && id.GetString() == "LevelXpValues")
            .SelectMany(l => l.GetProperty("values").EnumerateArray()).Select(v => Int(v, "value", 0))];

    /// <summary>Every row of the <c>craft</c> sheet.</summary>
    internal static List<Recipe> ParseRecipes(JsonDocument doc)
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
    internal static List<Tool> ParseTools(IReadOnlyList<Recipe> recipes, IReadOnlyDictionary<string, Item> items)
    {
        string[] first = ["Knowledge", "Workshop", "Anvil", "CookingPot", "BrewBarrel", "ApothecaryTable", "Navigation"];
        List<string> ids = [.. recipes.Select(r => r.Tool).Where(t => !t.StartsWith("Path", StringComparison.Ordinal)).Distinct()];
        return [.. ids.OrderBy(t => Array.IndexOf(first, t) is var i and >= 0 ? i : first.Length)
            .Select(t => new Tool(t, items.GetValueOrDefault(t)?.Name ?? t))];
    }

    /// <summary>The section titles of the <c>icon</c> sheet (the game's French until <see cref="ApplyEnglishGroups"/>).</summary>
    internal static Dictionary<string, string> ParseGroups(JsonDocument doc)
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

    /// <summary>The English section titles; cosmetic, failures are ignored.</summary>
    internal static void ApplyEnglishGroups(Dictionary<string, string> groups, XDocument? xml)
    {
        if (xml is null)
        {
            return;
        }

        try
        {
            foreach (XElement e in xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "icon")?.Elements() ?? [])
            {
                if (groups.ContainsKey(e.Name.LocalName) && Clean(e.Element("text")?.Value) is { } text)
                {
                    groups[e.Name.LocalName] = text;
                }
            }
        }
        catch (Exception e) when (e is XmlException or IOException)
        {
        }
    }

    /// <summary>The four Ways with their challenges (<c>counter</c>), knowledge (<c>craft</c>) and level rewards (<c>constant</c>/<c>bonus</c>). Texts are the game's French until <see cref="ApplyEnglishWays"/>.</summary>
    internal static List<Way> ParseWays(JsonDocument doc, IReadOnlyDictionary<string, Item> items)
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
        foreach (string way in WayIds)
        {
            JsonElement ic = icons.GetValueOrDefault(way);
            IconRef? icon = ic.ValueKind == JsonValueKind.Object && ic.TryGetProperty("icon", out JsonElement ico) ? ParseIcon(ico) : null;
            string name = ic.ValueKind == JsonValueKind.Object && ic.TryGetProperty("text", out JsonElement t) ? t.GetString() ?? way : way;
            string? desc = ic.ValueKind == JsonValueKind.Object && ic.TryGetProperty("desc", out JsonElement d) ? Clean(d.GetString()) : null;

            List<Challenge> challenges = [];
            foreach (JsonElement c in counters)
            {
                if (c.TryGetProperty("path", out JsonElement p) && p.GetString() == way && c.TryGetProperty("id", out JsonElement id) && id.GetString() is { } cid)
                {
                    JsonElement cp = c.TryGetProperty("props", out JsonElement cpp) && cpp.ValueKind == JsonValueKind.Object ? cpp : default;
                    int target = cp.ValueKind == JsonValueKind.Object ? Int(cp, "value", 0) : 0;
                    bool steps = cp.ValueKind == JsonValueKind.Object && (cp.TryGetProperty("thresholdXp", out _) || cp.TryGetProperty("incrementation", out _));
                    string? cdesc = c.TryGetProperty("desc", out JsonElement cd) ? Clean(cd.GetString()) : null;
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
                    string? text = bonuses.TryGetValue(bonusId, out JsonElement be) && be.TryGetProperty("desc", out JsonElement bd) ? Clean(bd.GetString()) : null;
                    double? rv = b.TryGetProperty("value", out JsonElement bv) && bv.ValueKind == JsonValueKind.Number ? bv.GetDouble() : null;
                    rewards.Add(new WayReward(level, title, text, bonusId, rv));
                }
            }

            result.Add(new Way(way, name, desc, icon, challenges, knowledge, rewards));
        }

        return result;
    }

    /// <summary>The game's English Way names, descriptions and challenge texts (<c>icon</c> and <c>counter</c> sheets); cosmetic, failures are ignored.</summary>
    internal static List<Way> ApplyEnglishWays(List<Way> ways, XDocument? xml)
    {
        if (xml is null)
        {
            return ways;
        }

        try
        {
            XElement? iconSheet = xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "icon");
            XElement? counterSheet = xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "counter");
            XElement? bonusSheet = xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "bonus");
            Dictionary<string, string> attrs = Names(xml);
            XElement? constantSheet = xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "constant");
            return [.. ways.Select(w =>
            {
                XElement? e = iconSheet?.Element(w.Id);
                return w with
                {
                    Name = Clean(e?.Element("text")?.Value) ?? w.Name,
                    Description = Clean(TextWithBreaks(e?.Element("desc"))) ?? w.Description,
                    Rewards = [.. w.Rewards.Select(r =>
                    {
                        string? title = Clean(constantSheet?.Element(w.Id)?.Element("props.bonuses")?.Element("line" + (r.Level - 2).ToString(CultureInfo.InvariantCulture))?.Element("title")?.Value);
                        string? text = r.BonusId is null ? null : Clean(bonusSheet?.Element(r.BonusId)?.Element("desc")?.Value);
                        return r with { Title = title ?? r.Title, Text = GameText.Fill(text ?? r.Text, r.Value, attrs) };
                    })],
                    Challenges = [.. w.Challenges.Select(c =>
                    {
                        XElement? ce = counterSheet?.Element(c.Id);
                        string? d = Clean(ce?.Element("desc")?.Value)?.Replace("::value::", c.Target.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
                        return c with { Name = Clean(ce?.Element("name")?.Value) ?? c.Name, Description = d ?? c.Description };
                    })],
                };
            })];
        }
        catch (Exception e) when (e is XmlException or IOException)
        {
            return ways;
        }
    }

    internal static Dictionary<string, Item> ParseItems(JsonDocument doc)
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
                        result[kind] = ParseItem(kind, line);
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

    /// <summary>Replaces the French names and descriptions of <c>data.cdb</c> with the game's English text, when that file exists. Cosmetic: any failure leaves the items as they are.</summary>
    internal static void ApplyEnglish(Dictionary<string, Item> items, XDocument? xml)
    {
        if (xml is null)
        {
            return;
        }

        try
        {
            XElement? sheet = xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "item");

            // A text can name another item by id, as in "<item>OilBrave</item> Concentrate".
            string? Named(string? text) => Clean(text is null ? null : Regex.Replace(text, @"<item>(\w+)</item>",
                m => sheet?.Element(m.Groups[1].Value)?.Element("name")?.Value ?? items.GetValueOrDefault(m.Groups[1].Value)?.Name ?? m.Groups[1].Value));

            foreach (XElement e in sheet?.Elements() ?? [])
            {
                if (items.TryGetValue(e.Name.LocalName, out Item? def))
                {
                    string? name = Named(e.Element("name")?.Value);
                    string? desc = Named(e.Element("desc")?.Value);
                    items[def.Kind] = def with { Name = name ?? def.Name, Description = desc ?? def.Description };
                }
            }
        }
        catch (Exception e) when (e is XmlException or IOException)
        {
        }
    }

    /// <summary>Replaces the French trait names and descriptions with the game's English text, when that file exists. Cosmetic: failures are ignored.</summary>
    internal static void ApplyEnglishTraits(Dictionary<string, Trait> traits, XDocument? xml)
    {
        if (xml is null)
        {
            return;
        }

        try
        {
            Dictionary<string, string> attrs = Names(xml);
            XElement? sheet = xml.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == "trait");
            foreach (XElement e in sheet?.Elements() ?? [])
            {
                if (traits.TryGetValue(e.Name.LocalName, out Trait? def))
                {
                    traits[def.Id] = def with { Name = Clean(e.Element("name")?.Value) ?? def.Name, Description = GameText.Fill(Clean(e.Element("desc")?.Value) ?? def.Description, GameText.NumbersOf(def.LevelVars is null ? def.Vars : null), attrs) };
                }
            }
        }
        catch (Exception e) when (e is XmlException or IOException)
        {
        }
    }

    private static IEnumerable<JsonElement> Lines(JsonDocument doc, string sheetName) =>
        doc.RootElement.GetProperty("sheets").EnumerateArray()
            .Where(s => s.GetProperty("name").GetString() == sheetName)
            .SelectMany(s => s.GetProperty("lines").EnumerateArray());

    /// <summary>The rows of a sheet by id. The game's files can repeat an id: the last row counts, as in <see cref="ParseItems(JsonDocument)"/>.</summary>
    private static Dictionary<string, JsonElement> ById(JsonDocument doc, string sheetName)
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

    /// <summary>The English texts of a sheet by id; the last one counts when an id is repeated.</summary>
    private static Dictionary<string, XElement> ById(XDocument? xml, string sheetName)
    {
        Dictionary<string, XElement> texts = new(StringComparer.Ordinal);
        foreach (XElement e in Sheet(xml, sheetName))
        {
            texts[e.Name.LocalName] = e;
        }

        return texts;
    }

    private static void AddNumbers(Dictionary<string, double> into, JsonElement obj)
    {
        foreach (JsonProperty p in obj.EnumerateObject().Where(p => p.Value.ValueKind == JsonValueKind.Number))
        {
            into[p.Name] = Math.Abs(p.Value.GetDouble());
        }
    }

    private static List<GoalCond> ReadConds(JsonElement owner, string property) =>
        owner.TryGetProperty(property, out JsonElement list) && list.ValueKind == JsonValueKind.Array
            ? [.. list.EnumerateArray().Select(c => new GoalCond(c.TryGetProperty("cond", out JsonElement k) ? k.GetString() ?? string.Empty : string.Empty,
                c.TryGetProperty("val", out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null, ReadConds(c, "subCond")))]
            : [];

    /// <summary>A goal's text: its tokens are paths into its own row (<c>::validateCond[0].val::</c>), and the game counts beside it how many times to do it.</summary>
    private static string? GoalText(string? text, JsonElement goal, Dictionary<string, string> names)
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

    private static string? Text(JsonElement row, string name) =>
        row.ValueKind == JsonValueKind.Object && row.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static Dictionary<string, int>? ReadStats(JsonElement unitClass) =>
        unitClass.TryGetProperty("stats", out JsonElement stats) && stats.ValueKind == JsonValueKind.Array
            ? stats.EnumerateArray()
                .Where(s => s.TryGetProperty("attribute", out JsonElement a) && a.GetString() is not null)
                .ToDictionary(s => s.GetProperty("attribute").GetString()!, s => Int(s, "value", 0))
            : null;

    /// <summary>The text of an export element with its <c>&lt;br/&gt;</c> children turned into line breaks (the game's XML keeps them as elements).</summary>
    private static string? TextWithBreaks(XElement? e) =>
        e is null ? null : string.Concat(e.Nodes().Select(n => n is XElement { Name.LocalName: "br" } ? "\n" : n is XElement x ? x.Value : n is XText t ? t.Value : string.Empty));

    private static IconRef? ParseIcon(JsonElement ic)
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

    /// <summary>Most recipe items have no name of their own, only the item they teach (<c>props.refItem</c>): they are named after it, once names are translated.</summary>
    private static void NameRecipes(Dictionary<string, Item> items, JsonDocument doc)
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

    /// <summary>
    /// The game's English text, from the first place that has a readable copy, and what was wrong with the places before it (null when <c>res.pak</c> had it).
    /// The text is null when no place has one.
    /// </summary>
    private static (XDocument? Texts, string? Problem) LoadEnglish(PakArchive res, string dir)
    {
        List<string> problems = [];
        foreach ((string place, Func<byte[]?> read) in EnglishPlaces(res, dir))
        {
            try
            {
                if (read() is not { } bytes)
                {
                    problems.Add($"{place}: missing");
                    continue;
                }

                using MemoryStream ms = new(bytes);
                XDocument texts = XDocument.Load(ms);
                if (texts.Descendants("sheet").Any(s => s.HasElements))
                {
                    return (texts, problems.Count == 0 ? null : string.Join("; ", [.. problems, $"{place}: used"]));
                }

                problems.Add($"{place}: holds no text");
            }
            catch (Exception e)
            {
                // Only names and descriptions are at stake: whatever is wrong with one copy, the next one is tried.
                problems.Add($"{place}: {e.GetType().Name}, {e.Message}");
            }
        }

        return (null, string.Join("; ", problems));
    }

    /// <summary>Where a copy of the English text can be: the game reads the one in <c>res.pak</c>; the others are for an install whose <c>res.pak</c> was changed.</summary>
    private static IEnumerable<(string Place, Func<byte[]?> Read)> EnglishPlaces(PakArchive res, string dir)
    {
        const string Name = "lang/export_en.xml";
        yield return ("res.pak", () => res.Contains(Name) ? res.Read(Name) : null);
        foreach (string path in Directory.GetFiles(dir, "*.pak").Where(p => !Path.GetFileName(p).Equals("res.pak", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
        {
            yield return (Path.GetFileName(path), () => new PakArchive(path) is var pak && pak.Contains(Name) ? pak.Read(Name) : null);
        }

        foreach (string file in new[] { Name, "res/" + Name, "export_en.xml", "base/export_en.xml" })
        {
            string path = Path.Combine(dir, file);
            yield return (file, () => File.Exists(path) ? File.ReadAllBytes(path) : null);
        }
    }

    /// <summary>Fills in each skill's damage and the effects the game explains next to it.</summary>
    private static void AddSkillNotes(Dictionary<string, Skill> skills, JsonDocument doc, XDocument xml, Dictionary<string, string> names)
    {
        Dictionary<string, Dictionary<string, double>> numbers = new(StringComparer.Ordinal);
        Dictionary<string, IconRef?> icons = new(StringComparer.Ordinal);
        foreach (JsonElement line in Lines(doc, "status"))
        {
            if (Text(line, "id") is { } id && line.TryGetProperty("props", out JsonElement props) && props.ValueKind == JsonValueKind.Object)
            {
                AddNumbers(numbers[id] = [], props);
                AddAttributes(numbers[id], line);
                icons[id] = line.TryGetProperty("icon", out JsonElement icon) ? ParseIcon(icon) : null;
            }
        }

        Dictionary<string, XElement> statuses = ById(xml, "status");
        SkillNote? Note(XElement? e) => e is not null && Clean(e.Element("name")?.Value ?? e.Element("text")?.Value) is { } name && Clean(TextWithBreaks(e.Element("desc"))) is { } desc
            ? new SkillNote(GameText.Fill(name, _ => null, names)!, GameText.PlainText(GameText.Fill(desc, GameText.NumbersOf(numbers.GetValueOrDefault(e.Name.LocalName)), names))!, icons.GetValueOrDefault(e.Name.LocalName))
            : null;
        SkillNote? vigilance = Note(Sheet(xml, "icon").FirstOrDefault(e => e.Name.LocalName == "Vigilance"));

        // The game leaves out some of the statuses its oils name (Fury, Burning): theirs are read from the text too.
        HashSet<string> oils = [.. Lines(doc, "item").Where(l => Text(l, "type") == "Oil" && l.TryGetProperty("props", out _)).Select(l => Text(l.GetProperty("props"), "passiveSkill")).OfType<string>()];
        Dictionary<string, string> texts = ById(xml, "skill").Where(e => oils.Contains(e.Key)).ToDictionary(e => e.Key, e => e.Value.Element("desc")?.Value ?? string.Empty, StringComparer.Ordinal);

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
                    notes.AddRange(shown.EnumerateArray().Select(s => Note(statuses.GetValueOrDefault(Text(s, "st") ?? string.Empty))));
                }
            }

            notes.AddRange(Regex.Matches(texts.GetValueOrDefault(id, string.Empty), @"\[(\w+)\]").Select(m => m.Groups[1].Value)
                .Where(s => icons.GetValueOrDefault(s) is not null).Select(s => Note(statuses.GetValueOrDefault(s))));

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

    private static IEnumerable<XElement> Sheet(XDocument? xml, string name) =>
        xml?.Descendants("sheet").FirstOrDefault(s => (string?)s.Attribute("name") == name)?.Elements() ?? [];

    /// <summary>English names for <c>[Tag]</c> markers: attributes, then statuses, then items, then icons (first match wins).</summary>
    private static Dictionary<string, string> Names(XDocument xml)
    {
        Dictionary<string, string> names = new(StringComparer.Ordinal);
        foreach ((string sheet, string field) in new[] { ("attribute", "name"), ("status", "name"), ("item", "name"), ("icon", "text"), ("skill", "name") })
        {
            foreach (XElement e in xml.Descendants("sheet").FirstOrDefault(x => (string?)x.Attribute("name") == sheet)?.Elements() ?? [])
            {
                if (Clean(e.Element(field)?.Value) is { } n && n != $"[{e.Name.LocalName}]")
                {
                    names.TryAdd(e.Name.LocalName, n);
                }
            }
        }

        // A name can be built on another one, as "[OilBrave] Concentrate".
        foreach ((string id, string name) in names.Where(n => n.Value.Contains('[', StringComparison.Ordinal)).ToList())
        {
            names[id] = GameText.Fill(name, _ => null, names)!;
        }

        return names;
    }

    /// <summary>The game draws some words as an icon, "gain (icon) 1": they are written out, unless the text says them itself right after.</summary>
    private static string NameIcons(string text)
    {
        text = Regex.Replace(text, @"<(ap|apt|happy|food|gold|TavernPrestige)>(.*?)</\1>(?!\s*(?:\w+\s+)?\[?(?:Valour|ActionPoint|Happiness|food))", m =>
        {
            string amount = m.Groups[2].Value.Trim();
            bool isNumber = !Regex.Replace(amount, "<[^>]+>|::.*?::", string.Empty).Any(char.IsLetter);
            return isNumber ? $"{amount} {IconWords[m.Groups[1].Value]}".TrimStart() : amount;
        });
        text = Regex.Replace(text, @"<img src=""/?(?:icon|item)/(\w+)""/>\s*(::\w+::|\d+)(?!\s*(?:[\[A-Z-]|patrons))", "$2 [$1]");
        return Regex.Replace(text, @"<(item|skill)>(\w+)</\1>", "[$2]");
    }

    private static string? Clean(string? text)
    {
        string? plain = text is null ? null : Regex.Replace(NameIcons(text), @"\s*<extra>.*?</extra>|<[^>]+>", string.Empty, RegexOptions.Singleline).Trim(); // extra: the damage the game works out in a fight
        return string.IsNullOrEmpty(plain) ? null : plain;
    }

    private static Item ParseItem(string kind, JsonElement line)
    {
        string name = line.TryGetProperty("name", out JsonElement n) && n.GetString() is { Length: > 0 } s ? s : kind;
        string? type = line.TryGetProperty("type", out JsonElement t) ? t.GetString() : null;
        string? desc = line.TryGetProperty("desc", out JsonElement ds) ? Clean(ds.GetString()) : null;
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

    private static bool Flag(JsonElement e, string prop) => e.TryGetProperty(prop, out JsonElement v) && v.ValueKind == JsonValueKind.True;

    private static double Num(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out JsonElement v) && v.TryGetDouble(out double d) ? d : 0;

    private static int Int(JsonElement e, string prop, int fallback) =>
        e.TryGetProperty(prop, out JsonElement v) && v.TryGetInt32(out int i) ? i : fallback;

    private GameCatalog? Load()
    {
        string? dir = locator.FindGameDir();
        string resPath = dir is null ? string.Empty : Path.Combine(dir, "res.pak");
        if (!File.Exists(resPath))
        {
            return null;
        }

        PakArchive resPak = new(resPath);
        string assetsPath = Path.Combine(dir!, "assets.pak");
        PakArchive? assetsPak = File.Exists(assetsPath) ? new PakArchive(assetsPath) : null;
        using JsonDocument cdb = JsonDocument.Parse(resPak.Read("data.cdb"));
        (XDocument? english, string? englishProblem) = LoadEnglish(resPak, dir!);
        Dictionary<string, Item> items = ParseItems(cdb);
        ApplyEnglish(items, english);
        NameRecipes(items, cdb);
        Dictionary<string, Trait> traits = ParseTraits(cdb);
        ApplyEnglishTraits(traits, english);
        Dictionary<string, UnitClass> classes = ParseUnitClasses(cdb);
        Dictionary<string, Skill> skills = ParseSkills(cdb);
        ApplyEnglishSkills(classes, skills, cdb, english);
        DescribeItems(items, skills, cdb, english);
        List<Recipe> recipes = ParseRecipes(cdb);
        Dictionary<string, string> groups = ParseGroups(cdb);
        ApplyEnglishGroups(groups, english);
        lock (gate)
        {
            res = resPak;
            assets = assetsPak;
        }

        return new GameCatalog
        {
            Items = items.Values,
            Traits = traits.Values,
            Classes = classes.Values,
            Skills = skills.Values,
            Goals = ParseGoals(cdb, english).Values,
            Ways = ApplyEnglishWays(ParseWays(cdb, items), english),
            Recipes = recipes,
            Tools = ParseTools(recipes, items),
            Groups = groups,
            LevelXp = ParseLevelXp(cdb),
            Language = english is null ? "fr" : "en",
            LanguageProblem = englishProblem,
        };
    }
}
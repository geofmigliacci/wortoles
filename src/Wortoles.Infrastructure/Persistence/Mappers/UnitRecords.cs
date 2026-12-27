using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>
/// Who joins and leaves the party, as the save writes it. A new member is written at the end of the host's <c>allUnits</c>, and its uid goes in the
/// three lists that name every party member (the order shown in game, the game's list of everything that lives on, the camp). One who leaves is
/// taken off all four.
/// </summary>
internal static class UnitRecords
{
    private const string ClassBase = "st.unit.UnitClassDataBase";
    private const string ClassProgress = "st.unit.ClassProgressXP";
    private const string SkillBars = "st.SkillsLayout";
    private const int BarSlots = 10;

    /// <summary>The flags the party members of a new game have.</summary>
    private const int PartyFlags = 69632;

    private static readonly string[] CampFields = ["content", "gridX", "gridY", "gridZ", "rotation", "slotIdx"];

    /// <summary>The objects written with a unit; their layout must be exactly this.</summary>
    private static readonly Dictionary<string, string[]> Layouts = new()
    {
        [SkillBars] = ["skillBars", "mode"],
        [SaveClasses.UnitClassesData] = ["unit", "system", "base", "plagued", "werewolf", "horseman"],
        [ClassBase] = ["unit", "kind", "_progress"],
        [ClassProgress] = ["unitClass", "xp", "level", "usedUpgrades"],
    };

    /// <summary>Bytes for each field of <c>st.Unit</c>. A save whose units have other fields is refused.</summary>
    private static readonly Dictionary<string, Func<NewUnit, byte[]>> FieldWriters = new()
    {
        ["persist"] = _ => [2],                                     // World
        ["name"] = n => EditPlan.WStr(n.Unit.Name!),
        ["woman"] = n => [(byte)((n.Unit.Look?.Woman ?? n.Recruit.Woman) ? 1 : 0)],
        ["flags"] = _ => EditPlan.WInt(PartyFlags),
        ["assignedTool"] = Zero,
        ["learntSkills"] = n => EditPlan.WStrings(n.Unit.LearntSkills),
        ["skillLevels"] = n => EditPlan.WList([.. n.Unit.SkillLevels.Select(e => (byte[])[.. EditPlan.WStr(e.Key), .. EditPlan.WInt(e.Value)])]),
        ["upgrades"] = n => UnitMapper.UpgradeBytes(n.Unit),
        ["status"] = n => EditPlan.WList([.. LycanthropyRecords.NewStatuses(n.Save, n.Unit, n.Added)]),
        ["skinData"] = n => n.Skin,
        ["originRegion"] = _ => EditPlan.WStr("Worldwide"),
        ["skinTextureIndex"] = n => n.Unit.HorseLook is { IsPony: true } pony ? HorseLookRecords.PonyBytes(pony) : [0],
        ["aptitudePoints"] = n => EditPlan.WInt(n.Unit.AptitudePoints),
        ["aptitudePointsPreselect"] = Empty,
        ["usedAptitudePoints"] = Zero,
        ["pastAttributesUps"] = Empty,
        ["rank"] = _ => EditPlan.WStr("None"),
        ["weapon"] = n => Gear(n, n.Recruit.Uids[4], n.Recruit.Gear?.Weapon, SaveClasses.Weapon),
        ["secondaryWeapon"] = Zero,
        ["horseWeapon"] = Zero,
        ["left"] = n => Gear(n, n.Recruit.Uids[5], n.Recruit.Gear?.LeftHand, SaveClasses.Armor), // the save stores a shield as an armor
        ["armor"] = n => Gear(n, n.Recruit.Uids[6], n.Recruit.Gear?.Armor, SaveClasses.Armor),
        ["helmet"] = Zero,
        ["trinket0"] = Zero,
        ["trinket1"] = Zero,
        ["trinket2"] = Zero,
        ["trinket3"] = Zero,
        ["baseSalary"] = n => EditPlan.WInt(n.Unit.Salary),
        ["dueSalary"] = Zero,
        ["traits"] = Traits,
        ["job"] = n => EditPlan.WInt(n.Unit.Job?.Uid ?? 0),
        ["jobsLevel"] = n => JobMapper.LevelBytes(n.Unit),
        ["crewJob"] = Zero,
        ["playerJoinedTime"] = n => BitConverter.GetBytes(n.Time),
        ["deathTime"] = _ => BitConverter.GetBytes(0f),
        ["deathRegion"] = Zero,
        ["deathPlayerColor"] = Zero,
        ["ransomGold"] = Zero,
        ["wasElement"] = Zero,
        ["wasType"] = Zero,
        ["counterMap"] = Zero,
        ["title"] = Zero,
        ["foeTitleIdx"] = Zero,
        ["merchantTitleIdx"] = Zero,
        ["owner"] = n => EditPlan.WInt(n.Party.Host.Uid),
        ["relations"] = Zero,
        ["trusts"] = Empty,
        ["specializedSkill"] = Zero,
        ["skillsLayouts"] = n => EditPlan.WList([Bars(n)]),
        ["systemData"] = n => EditPlan.WList([[.. EditPlan.WInt(n.Party.ClassManager), .. ClassData(n)]]),
        ["armorDamageEvent"] = Zero,
    };

    /// <summary>Why this save's party cannot change; null when it can.</summary>
    public static string? Refusal(SaveContext save)
    {
        List<ClassSchema> classes = save.Graph.Walk.Header.Classes;
        bool known = classes.FirstOrDefault(c => c.Name == SaveClasses.Unit) is { } unit
            && unit.Names.Length == FieldWriters.Count && unit.Names.All(n => n is not null && FieldWriters.ContainsKey(n))
            && Layouts.All(l => classes.FirstOrDefault(c => c.Name == l.Key)?.Names.SequenceEqual(l.Value) == true);
        return known && LycanthropyRecords.IsKnown(save.Graph.Walk.Header) && Party.Find(save) is not null ? null
            : "Fighters cannot be added to or removed from this save: it stores its party differently from what this editor writes. If it is an older save, load it in Wartales, save it there and open it again.";
    }

    /// <summary>Writes the units the save does not have yet; gives the objects that adds.</summary>
    public static IReadOnlyList<(int Uid, string Class)> Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        List<Unit> units = [.. campaign.Units.Where(u => !save.Graph.Contains(u.Uid))];
        if (units.Count == 0)
        {
            return [];
        }

        if (Party.Find(save) is not { } party)
        {
            throw new NotSupportedException(Refusal(save));
        }

        float time = save.Graph.OfClass(SaveClasses.GameState).First().Get<float>("time");
        List<(int, string)> added = [];
        Append(save, plan, party.Units, [.. units.Select(u => UnitBytes(new NewUnit(save, party, u, u.Recruit!, Skin(save, campaign, u), time, added)))]);

        byte[][] uids = [.. units.Select(u => EditPlan.WInt(u.Uid))];
        Append(save, plan, party.Lasting, uids);
        Append(save, plan, party.Camp, [.. CampSpots(party.Camp).Take(units.Count).Zip(uids, CampEntry)]);
        if (party.Order is { } order)
        {
            Append(save, plan, order, uids);
        }

        return added;
    }

    /// <summary>The party members of the save that the campaign no longer has.</summary>
    public static IReadOnlySet<int> Leaving(SaveContext save, Campaign campaign)
    {
        HashSet<int> kept = [.. campaign.Units.Select(u => u.Uid)];
        return save.Graph.OfClass(SaveClasses.Player).FirstOrDefault() is { } host
            ? save.Graph.FollowAll(host, "allUnits").Select(u => u.Uid).Where(u => !kept.Contains(u)).ToHashSet()
            : [];
    }

    /// <summary>
    /// The edits that take <paramref name="leaving"/> off the party's lists, with the objectives that are theirs. Other mentions stay (a comrade's
    /// memories, an arena's list), so the edits go through the <see cref="Relinker"/>.
    /// </summary>
    public static EditPlan Remove(SaveContext save, IReadOnlySet<int> leaving)
    {
        SaveGraph graph = save.Graph;
        Party party = Party.Find(save) ?? throw new NotSupportedException(Refusal(save));
        EditPlan plan = new();
        bool Leaves(object? item) => item is Ref r && leaving.Contains(r.Uid);
        Cut(save, plan, party.Units, Leaves);
        Cut(save, plan, party.Lasting, Leaves);
        if (party.Order is { } order)
        {
            Cut(save, plan, order, Leaves);
        }

        if (graph.OfClass("st.player.GoalManager").FirstOrDefault()?.Field("goals") is { Value: List<object?> } goals)
        {
            Cut(save, plan, goals, goal => Leaves(graph.Follow(graph.Follow(goal), "def")?.Field("unit")?.Value));
        }

        CutCamp(save, plan, party.Camp, leaving);
        return plan;
    }

    /// <summary>Adds items at the end of an array field.</summary>
    internal static void Append(SaveContext save, EditPlan plan, FieldSpan array, byte[][] items) => EditList(save, plan, array, _ => false, items);

    /// <summary>Takes items out of an array of objects.</summary>
    internal static void Cut(SaveContext save, EditPlan plan, FieldSpan array, Predicate<object?> drop) => EditList(save, plan, array, drop, []);

    /// <summary>Takes items out of an array of objects and adds others at its end, leaving the bytes of those that stay to other edits.</summary>
    internal static void EditList(SaveContext save, EditPlan plan, FieldSpan array, Predicate<object?> drop, byte[][] items)
    {
        List<object?> old = (List<object?>)array.Value!;
        int at = array.Start + save.VarintLength(array.Start);
        int count = old.Count + items.Length;
        foreach (object? item in old)
        {
            int end = save.Graph.Follow(item) is { } target && target.Begin == at ? target.End : at + save.VarintLength(at); // in full here, or its uid
            if (drop(item))
            {
                plan.Add(new Splice(at, end - at, []));
                count--;
            }

            at = end;
        }

        if (items.Length > 0)
        {
            plan.Add(new Splice(array.End, 0, [.. items.SelectMany(i => i)]));
        }

        if (count != old.Count)
        {
            plan.Add(new Splice(array.Start, save.VarintLength(array.Start), EditPlan.WInt(count + 1)));
        }
    }

    /// <summary>
    /// The start of a new object: its uid, then its class key. The key is left out when the field can hold no other class, which the save marks on
    /// the class <paramref name="declared"/> for the field (the object's own class, unless given).
    /// </summary>
    internal static byte[] Head(SaveContext save, List<(int Uid, string Class)> added, int uid, string cls, string? declared = null)
    {
        added.Add((uid, cls));
        bool final = save.Graph.Walk.Header.Classes.FirstOrDefault(c => c.Name == (declared ?? cls))?.IsFinal == true;
        return final ? EditPlan.WInt(uid) : [.. EditPlan.WInt(uid), .. BitConverter.GetBytes((ushort)HxbitHeader.ClassHash(cls)).Reverse()];
    }

    /// <summary>0, false or null.</summary>
    private static byte[] Zero(NewUnit unit) => [0];

    /// <summary>A list with nothing in it.</summary>
    private static byte[] Empty(NewUnit unit) => [1];

    /// <summary>Takes units out of the camp. Its entries are read as <see cref="CampEntry"/> writes them.</summary>
    private static void CutCamp(SaveContext save, EditPlan plan, FieldSpan camp, IReadOnlySet<int> leaving)
    {
        int cut = 0;
        foreach (BackRef mention in save.Graph.Walk.BackRefs.Where(b => leaving.Contains(b.Uid) && camp.Range.Contains(b.At)))
        {
            if (save.Body[mention.At - 2] != 2 || save.Body[mention.At - 1] != 1)
            {
                continue; // named by something else in the camp
            }

            int end = mention.At + mention.Length;
            for (int i = 1; i < CampFields.Length; i++)
            {
                end += save.VarintLength(end);
            }

            plan.Add(new Splice(mention.At - 2, end - mention.At + 2, []));
            cut++;
        }

        if (cut > 0)
        {
            plan.Add(new Splice(camp.Start, save.VarintLength(camp.Start), EditPlan.WInt(((List<object?>)camp.Value!).Count - cut + 1)));
        }
    }

    private static byte[] UnitBytes(NewUnit n)
    {
        ClassSchema schema = n.Save.Graph.Walk.Header.Classes.First(c => c.Name == SaveClasses.Unit);
        return [.. Head(n, n.Unit.Uid, SaveClasses.Unit), .. schema.Names.SelectMany(f => FieldWriters[f!](n))];
    }

    private static byte[] Head(NewUnit n, int uid, string cls, string? declared = null) => Head(n.Save, n.Added, uid, cls, declared);

    private static byte[] Gear(NewUnit n, int uid, string? kind, string cls)
    {
        if (kind is null || ItemRecords.Refusal(n.Save.Graph.Walk.Header, cls) is not null)
        {
            return [0];
        }

        n.Added.Add((uid, cls));
        return ItemRecords.Object(n.Save, cls, uid, kind, level: 1);
    }

    private static byte[] Traits(NewUnit n)
    {
        n.Added.AddRange(n.Unit.Traits.Select(t => (t.Uid, SaveClasses.UnitTrait)));
        return EditPlan.WList([.. n.Unit.Traits.Select(t => UnitMapper.TraitBytes(t, UnitMapper.OwnedBy(n.Unit)))]);
    }

    /// <summary>One skill bar, with the starting skill the unit has in its first slot.</summary>
    private static byte[] Bars(NewUnit n)
    {
        string? start = n.Unit.Skills?.Tiers.FirstOrDefault(t => t.Level == 0)?.Skills.FirstOrDefault(s => n.Unit.LearntSkills.Contains(s.Id))?.Id;
        byte[] bar = EditPlan.WList([.. Enumerable.Range(0, BarSlots).Select(i => i == 0 && start is not null ? EditPlan.WStr(start) : [0])]);
        return [.. Head(n, n.Recruit.Uids[0], SkillBars), .. EditPlan.WList([bar]), 1]; // mode = Default
    }

    private static byte[] ClassData(NewUnit n)
    {
        byte[] unit = EditPlan.WInt(n.Unit.Uid);
        int classBase = n.Recruit.Uids[2];
        return
        [
            .. Head(n, n.Recruit.Uids[1], SaveClasses.UnitClassesData, "st.SystemUnitData"), .. unit, .. EditPlan.WInt(n.Party.ClassManager),
            .. Head(n, classBase, ClassBase), .. unit, .. EditPlan.WStr(n.Unit.Kind!),
            .. Head(n, n.Recruit.Uids[3], ClassProgress), .. EditPlan.WInt(classBase),
            .. EditPlan.WInt(n.Unit.Xp), .. EditPlan.WInt(n.Unit.Level), .. EditPlan.WInt(n.Unit.UsedUpgrades),
            0, .. n.Unit.LycanthropeForm is null ? [0] : LycanthropyRecords.FormBytes(n.Save, n.Unit, n.Added), 0, // plagued, werewolf, horseman
        ];
    }

    /// <summary>
    /// The newcomer's look: a person or a war horse has the one chosen in the editor, or else gets that of a villager or fighter, or of a war horse,
    /// of the save. The save keeps none for the other animals.
    /// </summary>
    private static byte[] Skin(SaveContext save, Campaign campaign, Unit unit)
    {
        bool horse = unit.Recruit!.IsMount;
        HashSet<string> people = [.. campaign.Catalog.Recruits.Where(c => c.WeaponType is not null).Select(c => c.Id)];
        if (!horse && !people.Contains(unit.ClassId))
        {
            return [0];
        }

        List<ObjectRecord> models = [.. campaign.Units
            .Where(u => save.Graph.Contains(u.Uid) && (horse ? u.ClassId == "WarHorse" : u.ClassId == "Civil" || people.Contains(u.ClassId)))
            .Select(u => save.Graph[u.Uid])];
        if (unit.Look is { } chosen && models.FirstOrDefault(o => LookRecords.Read(save, o) is not null) is { } model)
        {
            return LookRecords.Bytes(model, chosen);
        }

        if (unit.HorseLook is { } coat && models.FirstOrDefault(o => HorseLookRecords.Read(save, o, "WarHorse") is not null) is { } horseModel)
        {
            return HorseLookRecords.Bytes(horseModel, coat);
        }

        List<FieldSpan> looks = [.. models
            .Where(o => horse || o.Get<bool>("woman") == unit.Recruit.Woman)
            .Select(o => o.Field("skinData"))
            .OfType<FieldSpan>()
            .Where(f => f.Value is Dictionary<string, object?> look && look.ContainsKey(horse ? "coatColor" : "face") && !LookRecords.IsSpecial(look))];
        if (looks.Count == 0)
        {
            throw new NotSupportedException($"This save has no {(horse ? "war horse" : "character")} whose look {unit.Name} could take.");
        }

        FieldSpan taken = looks[unit.Uid % looks.Count];
        return save.Body[taken.Start..taken.End];
    }

    private static byte[] CampEntry((int X, int Y) spot, byte[] uid) =>
        [2, 1, .. uid, .. EditPlan.WInt(spot.X), .. EditPlan.WInt(spot.Y), 0, 0, .. EditPlan.WInt(-1)]; // content = Unit(uid), gridZ, rotation, no slot

    /// <summary>Places in the camp, away from what is there as long as there is room.</summary>
    private static IEnumerable<(int X, int Y)> CampSpots(FieldSpan camp)
    {
        List<(int X, int Y)> taken = [.. ((List<object?>)camp.Value!).OfType<Dictionary<string, object?>>().Select(e => ((int)e["gridX"]!, (int)e["gridY"]!))];
        for (int y = 14; y <= 26; y += 4)
        {
            for (int x = 14; x <= 30; x += 4)
            {
                if (taken.All(t => Math.Abs(t.X - x) >= 3 || Math.Abs(t.Y - y) >= 3))
                {
                    yield return (x, y);
                }
            }
        }

        while (true)
        {
            yield return (22, 22); // units may share a place: the game's own saves have some
        }
    }

    /// <summary>One unit being written. Every object written for it is noted in <paramref name="Added"/>.</summary>
    private sealed record NewUnit(SaveContext Save, Party Party, Unit Unit, Recruit Recruit, byte[] Skin, float Time, List<(int Uid, string Class)> Added);

    /// <summary>Where the save keeps the party. <paramref name="Order"/> is the order shown in game; null when the save has none.</summary>
    private sealed record Party(ObjectRecord Host, int ClassManager, FieldSpan Units, FieldSpan Lasting, FieldSpan Camp, FieldSpan? Order)
    {
        /// <summary>Null when something is missing or stored in another way.</summary>
        public static Party? Find(SaveContext save)
        {
            SaveGraph graph = save.Graph;
            if (graph.OfClass(SaveClasses.Player).FirstOrDefault() is not { } host
                || host.Field("allUnits") is not { Value: List<object?> { Count: > 0 } members } units
                || graph.OfClass(SaveClasses.GameState).FirstOrDefault()?.Field("persistStates") is not { Value: List<object?> } lasting
                || graph.OfClass("st.player.Camp").FirstOrDefault()?.Field("entries") is not { Value: List<object?> } camp
                || CampLayout(graph.Walk.Header)?.SequenceEqual(CampFields) != true
                || graph.Follow(members[0])?.Get<List<MapEntry>>("systemData")?.Where(e => graph.Follow(e.Value)?.Class == SaveClasses.UnitClassesData)
                    .Select(e => e.Key).FirstOrDefault() is not Ref manager)
            {
                return null;
            }

            if (host.Field("uiPrefs") is not { Value: Dictionary<string, object?> prefs } ui || prefs.GetValueOrDefault("orderedUnits") is not List<object?> shown)
            {
                return new Party(host, manager.Uid, units, lasting, camp, null);
            }

            return prefs.Keys.Last() == "orderedUnits" && OrderStart(save, ui, shown) is { } start
                ? new Party(host, manager.Uid, units, lasting, camp, new FieldSpan(start, ui.End, shown))
                : null;
        }

        /// <summary>
        /// Where the list starts, its count included: just before its first unit. That unit can be written in full there: one that left the party may
        /// still be listed. Null when the bytes are not what the list should start with.
        /// </summary>
        private static int? OrderStart(SaveContext save, FieldSpan ui, List<object?> shown)
        {
            byte[] count = EditPlan.WInt(shown.Count + 1);
            int first = ui.End;
            if (shown.Count > 0)
            {
                int? uid = shown[0] is Ref top ? top.Uid : null;
                WalkResult walk = save.Graph.Walk;
                first = walk.BackRefs.Where(b => b.Uid == uid).Select(b => b.At)
                    .Concat(walk.Objects.Where(o => o.Uid == uid).Select(o => o.Begin))
                    .Where(ui.Range.Contains)
                    .DefaultIfEmpty(-1).Min();
            }

            int start = first - count.Length;
            return start >= ui.Start && save.Body.AsSpan(start, count.Length).SequenceEqual(count) ? start : null;
        }

        private static IEnumerable<string?>? CampLayout(HxbitHeader header) =>
            header.Classes.FirstOrDefault(c => c.Name == "st.player.Camp") is { } camp
                ? camp.Types[Array.IndexOf(camp.Names, "entries")]?.Inner?.Fields?.Select(f => f.Name)
                : null;
    }
}
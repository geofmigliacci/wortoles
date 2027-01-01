using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>
/// Who joins the party, as the save writes it: a new member is written at the end of the host's <c>allUnits</c>, and its uid goes in the other lists
/// of the <see cref="PartyRecord"/>.
/// </summary>
internal static class UnitWriter
{
    private const string ClassBase = "st.unit.UnitClassDataBase";
    private const string ClassProgress = "st.unit.ClassProgressXP";
    private const string SkillBars = "st.SkillsLayout";
    private const int BarSlots = 10;

    /// <summary>The flags the party members of a new game have.</summary>
    private const int PartyFlags = 69632;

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
        ["job"] = n => EditPlan.WInt(n.Unit.Traits.Job?.Uid ?? 0),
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
        return known && PartyRecord.Find(save) is not null ? null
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

        if (PartyRecord.Find(save) is not { } party)
        {
            throw new NotSupportedException(Refusal(save));
        }

        float time = save.Graph.OfClass(SaveClasses.GameState).First().Get<float>("time");
        List<(int, string)> added = [];
        ArrayEdits.Append(save, plan, party.Units, [.. units.Select(u => UnitBytes(new NewUnit(save, party, u, u.Recruit!, Skin(save, campaign, u), time, added)))]);

        byte[][] uids = [.. units.Select(u => EditPlan.WInt(u.Uid))];
        ArrayEdits.Append(save, plan, party.Lasting, uids);
        CampRecords.Append(save, plan, party.Camp, uids);
        if (party.Order is { } order)
        {
            ArrayEdits.Append(save, plan, order, uids);
        }

        return added;
    }

    /// <summary>0, false or null.</summary>
    private static byte[] Zero(NewUnit unit) => [0];

    /// <summary>A list with nothing in it.</summary>
    private static byte[] Empty(NewUnit unit) => [1];

    private static byte[] UnitBytes(NewUnit n)
    {
        ClassSchema schema = n.Save.Graph.Walk.Header.Classes.First(c => c.Name == SaveClasses.Unit);
        return [.. Head(n, n.Unit.Uid, SaveClasses.Unit), .. schema.Names.SelectMany(f => FieldWriters[f!](n))];
    }

    private static byte[] Head(NewUnit n, int uid, string cls, string? declared = null) => ObjectHead.Bytes(n.Save, n.Added, uid, cls, declared);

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
            0, .. n.Unit.Lycanthropy.Form is null ? [0] : LycanthropyRecords.FormBytes(n.Save, n.Unit, n.Added), 0, // plagued, werewolf, horseman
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

    /// <summary>One unit being written. Every object written for it is noted in <paramref name="Added"/>.</summary>
    private sealed record NewUnit(SaveContext Save, PartyRecord Party, Unit Unit, Recruit Recruit, byte[] Skin, float Time, List<(int Uid, string Class)> Added);
}
using System.Collections;

using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Units, their traits and skills.</summary>
internal sealed class UnitMapper : ISaveMapper
{
    /// <summary>The bits of a unit's <c>flags</c> (the game's <c>st.UnitFlag</c>) about its name.</summary>
    private const int LockName = 1 << 6;
    private const int WasRenamed = 1 << 11;

    private const string TraitClass = SaveClasses.UnitTrait;
    private static readonly string[] TraitFields = ["persist", "kind", "level", "xp", "hidden", "target"];

    public void Read(SaveContext save, Campaign campaign)
    {
        SaveGraph graph = save.Graph;
        HashSet<int> party = graph.OfClass(SaveClasses.Player).FirstOrDefault() is { } player
            ? [.. graph.FollowAll(player, "allUnits").Select(u => u.Uid)]
            : [];
        string? refusal = TraitRefusal(graph.Walk.Header);
        bool knownLycanthropy = LycanthropyRecords.IsKnown(graph.Walk.Header);
        List<Unit> units = [];
        foreach (ObjectRecord o in graph.OfClass(SaveClasses.Unit))
        {
            // Newer saves keep level, xp and class outside the unit; older ones on it.
            ObjectRecord holder = ProgressOf(graph, o) ?? o;
            ObjectRecord? classBase = ClassBase(graph, o);
            UnitField stored =
                (holder.Field("level") is null ? UnitField.None : UnitField.Level)
                | (holder.Field("xp") is null ? UnitField.None : UnitField.Xp)
                | (holder.Field("usedUpgrades") is null ? UnitField.None : UnitField.UsedUpgrades)
                | (o.Field("aptitudePoints") is null ? UnitField.None : UnitField.AptitudePoints)
                | (o.Field("upgrades") is null ? UnitField.None : UnitField.Upgrades)
                | (o.Field("learntSkills") is null ? UnitField.None : UnitField.LearntSkills)
                | (o.Field("skillLevels") is null ? UnitField.None : UnitField.SkillLevels)
                | (o.Field("kind") is null && classBase is null ? UnitField.None : UnitField.Class)
                | (o.Field("traits") is null ? UnitField.None : UnitField.Traits)
                | (o.Field("baseSalary") is null ? UnitField.None : UnitField.Salary)
                | (o.Get<string>("name") is null || o.Field("flags")?.Value is not int flags || (flags & LockName) != 0 ? UnitField.None : UnitField.Name);
            string? kind = o.Get<string>("kind") ?? classBase?.Get<string>("kind");
            FieldSpan? form = LycanthropyRecords.FormField(graph, o);
            if (knownLycanthropy && form is not null && party.Contains(o.Uid) && campaign.Catalog.FindClass(kind ?? string.Empty)?.WeaponType is not null)
            {
                stored |= UnitField.Lycanthropy;
            }

            Unit unit = new(campaign, o.Uid)
            {
                Name = o.Get<string>("name"),
                Class = o.Get<string>("overrideUnitClass"),
                InParty = party.Contains(o.Uid),
                MountUid = ClassData(graph, o).Select(d => graph.Follow(graph.Follow(d, "horseman"), "mount")?.Uid).FirstOrDefault(m => m is not null),
                Stored = stored,
                TraitRefusal = refusal,
            };
            List<ObjectRecord> traits = graph.FollowAll(o, "traits");
            unit.Load(
                kind,
                holder.Get<int>("level"),
                o.Get<int>("aptitudePoints"),
                holder.Get<int>("xp"),
                holder.Get<int>("usedUpgrades"),
                Upgrades(o),
                o.Strings("learntSkills"),
                SkillLevels(o),
                traits.Select(t => new UnitTrait(t.Uid, t.Get<string>("kind") ?? "?", t.Get<int>("level"), t.Get<int>("xp"), campaign.Catalog.FindTrait(t.Get<string>("kind") ?? "?"))
                {
                    IsPinned = graph.WouldDangle([t.Range], JobPointingAt(o, [t])?.Range),
                }),
                o.Get<int>("baseSalary"));
            if (stored.HasFlag(UnitField.Lycanthropy))
            {
                string? turnsInto = graph.Follow(form!.Value)?.Get<string>("kind");
                unit.LoadLycanthropy(turnsInto, turnsInto is null ? null : LycanthropyRecords.Injections(graph, o, campaign.Catalog).FirstOrDefault()?.Get<string>("kind"));
            }

            unit.LoadLook(LookRecords.Read(save, o));
            unit.LoadHorseLook(HorseLookRecords.Read(save, o, unit.ClassId));
            unit.Skills = SkillTree.Create(unit, campaign.Catalog);
            units.Add(unit);
        }

        campaign.Units = units;
        campaign.WhyNotChangeParty = UnitRecords.Refusal(save);
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        List<ByteRange> gone = [];
        List<(int Uid, string Class)> added = [.. UnitRecords.Write(save, campaign, plan)];
        foreach (Unit unit in campaign.Units.Where(u => save.Graph.Contains(u.Uid)))
        {
            ObjectRecord o = save.Graph[unit.Uid];
            ObjectRecord holder = ProgressOf(save.Graph, o) ?? o;
            WriteName(plan, o, unit);
            WriteInt(plan, holder.Field("level"), unit.Level);
            WriteInt(plan, holder.Field("xp"), unit.Xp);
            WriteInt(plan, holder.Field("usedUpgrades"), unit.UsedUpgrades);
            WriteInt(plan, o.Field("aptitudePoints"), unit.AptitudePoints);
            WriteInt(plan, o.Field("baseSalary"), unit.Salary);
            WriteUpgrades(plan, o, unit);
            WriteSkills(save.Graph, plan, o, unit);
            WriteTraits(save, plan, o, unit, gone, added);
            LookRecords.Write(plan, o, unit);
            HorseLookRecords.Write(plan, o, unit);
            LycanthropyRecords.Write(save, campaign.Catalog, plan, o, unit, gone, added);
        }

        return new ObjectDelta(gone, added);
    }

    /// <summary>The unit's <c>UnitClassesData</c> objects: <c>systemData</c> maps the class manager to one.</summary>
    internal static IEnumerable<ObjectRecord> ClassData(SaveGraph graph, ObjectRecord unit) =>
        (unit.Get<List<MapEntry>>("systemData") ?? [])
            .Select(e => graph.Follow(e.Value)).OfType<ObjectRecord>().Where(d => d.Class == SaveClasses.UnitClassesData);

    internal static byte[] UpgradeBytes(Unit unit) =>
        EditPlan.WList([.. unit.Upgrades.Select(u => (byte[])[2, .. EditPlan.WStr(u.Attribute), (byte)(u.Base ? 1 : 0), .. EditPlan.WInt(u.Value)])]);

    /// <summary>The <c>persist</c> field of a trait that lives with its unit.</summary>
    internal static byte[] OwnedBy(Unit unit) => [6, .. EditPlan.WInt(unit.Uid)];

    /// <summary>A trait the save does not have yet.</summary>
    internal static byte[] TraitBytes(UnitTrait trait, byte[] persist) =>
    [
        .. EditPlan.WInt(trait.Uid),
        .. BitConverter.GetBytes((ushort)HxbitHeader.ClassHash(TraitClass)).Reverse(),
        .. persist,
        .. EditPlan.WStr(trait.Kind),
        .. EditPlan.WInt(trait.Level),
        .. EditPlan.WInt(trait.Xp),
        1, 0, 0, // hidden = false, target = null
    ];

    private static void WriteInt(EditPlan plan, FieldSpan? field, int value)
    {
        if (field is not null && (field.Value as int? ?? 0) != value)
        {
            plan.SetInt(field, value);
        }
    }

    /// <summary>As the game renames a unit: one whose name changed by more than its case is marked, or the game may put a character's first name back.</summary>
    private static void WriteName(EditPlan plan, ObjectRecord o, Unit unit)
    {
        if (o.Get<string>("name") is not { } old || unit.Name is not { } name || name == old)
        {
            return;
        }

        plan.Set(o.Field("name")!, EditPlan.WStr(name));
        if (!string.Equals(name.Trim(), old.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            WriteInt(plan, o.Field("flags"), o.Get<int>("flags") | WasRenamed);
        }
    }

    private static void WriteUpgrades(EditPlan plan, ObjectRecord o, Unit unit)
    {
        if (o.Field("upgrades") is { } field && !Upgrades(o).SequenceEqual(unit.Upgrades))
        {
            plan.Set(field, UpgradeBytes(unit));
        }
    }

    private static void WriteSkills(SaveGraph graph, EditPlan plan, ObjectRecord o, Unit unit)
    {
        List<string> learnt = o.Strings("learntSkills");
        if (o.Field("learntSkills") is { } skills && !learnt.SequenceEqual(unit.LearntSkills))
        {
            plan.Set(skills, EditPlan.WStrings(unit.LearntSkills));
            HashSet<string> removed = [.. learnt.Except(unit.LearntSkills)];
            if (removed.Count > 0)
            {
                foreach (ObjectRecord layout in graph.FollowAll(o, "skillsLayouts"))
                {
                    ClearFromBars(plan, layout, removed);
                }
            }
        }

        ObjectRecord? holder = o.Field("kind") is not null ? o : ClassBase(graph, o);
        if (holder?.Field("kind") is { } kind && unit.Kind is not null && kind.Value as string != unit.Kind)
        {
            plan.Set(kind, EditPlan.WStr(unit.Kind));
        }

        Dictionary<string, int> levels = SkillLevels(o);
        if (o.Field("skillLevels") is { } field && (levels.Count != unit.SkillLevels.Count || unit.SkillLevels.Any(e => !levels.TryGetValue(e.Key, out int l) || l != e.Value)))
        {
            plan.Set(field, EditPlan.WList([.. unit.SkillLevels.Select(e => (byte[])[.. EditPlan.WStr(e.Key), .. EditPlan.WInt(e.Value)])]));
        }
    }

    /// <summary>Takes unlearned skills off the skill bars.</summary>
    private static void ClearFromBars(EditPlan plan, ObjectRecord layout, HashSet<string> removed)
    {
        if (layout.Field("skillBars") is not { Value: IList outer } bars
            || !outer.Cast<object?>().Any(bar => bar is IList l && l.Cast<object?>().Any(x => x is string s && removed.Contains(s))))
        {
            return;
        }

        plan.Set(bars, EditPlan.WList([.. outer.Cast<object?>().Select(bar => bar is IList inner
            ? EditPlan.WList([.. inner.Cast<object?>().Select(slot => slot is string s && !removed.Contains(s) ? EditPlan.WStr(s) : [0])])
            : [0])]));
    }

    /// <summary>Edits the trait array item by item: a relationship can hold other units, which have edits of their own.</summary>
    private static void WriteTraits(SaveContext save, EditPlan plan, ObjectRecord o, Unit unit, List<ByteRange> gone, List<(int Uid, string Class)> added)
    {
        List<ObjectRecord> old = save.Graph.FollowAll(o, "traits");
        if (old.Select(t => (t.Uid, Kind: t.Get<string>("kind") ?? "?", Level: t.Get<int>("level"), Xp: t.Get<int>("xp")))
            .SequenceEqual(unit.Traits.Select(t => (t.Uid, t.Kind, t.Level, t.Xp))))
        {
            return;
        }

        List<ObjectRecord> dropped = [.. old.Where(t => unit.Traits.All(w => w.Uid != t.Uid))];
        FieldSpan? job = JobPointingAt(o, dropped);
        if (save.Graph.WouldDangle([.. dropped.Select(t => t.Range)], job?.Range))
        {
            throw new NotSupportedException("A removed trait holds the only copy of data the rest of the save uses (a relationship holds the other character), so it cannot be removed.");
        }

        FieldSpan field = o.Field("traits")!;
        if (dropped.Any(t => !field.Range.Contains(t.Range)))
        {
            throw new NotSupportedException("A trait is stored outside its unit; it cannot be removed.");
        }

        foreach (UnitTrait trait in unit.Traits.Where(t => save.Graph.Contains(t.Uid)))
        {
            WriteInt(plan, save.Graph[trait.Uid].Field("level"), trait.Level);
            WriteInt(plan, save.Graph[trait.Uid].Field("xp"), trait.Xp);
        }

        FieldSpan? owner = old.FirstOrDefault()?.Field("persist");
        byte[] persist = owner is null ? OwnedBy(unit) : save.Body[owner.Start..owner.End];
        List<UnitTrait> fresh = [.. unit.Traits.Where(t => !save.Graph.Contains(t.Uid))];
        UnitRecords.EditList(save, plan, field, item => item is Ref r && dropped.Any(d => d.Uid == r.Uid), [.. fresh.Select(t => TraitBytes(t, persist))]);
        added.AddRange(fresh.Select(t => (t.Uid, TraitClass)));
        gone.AddRange(dropped.Select(t => t.Range)); // a job field pointing at one is rewritten by the JobMapper
    }

    /// <summary>The unit's <c>job</c> field when it points at one of <paramref name="traits"/>: the job is one of the unit's traits (the JobMapper writes the field).</summary>
    private static FieldSpan? JobPointingAt(ObjectRecord unit, List<ObjectRecord> traits) =>
        unit.Field("job") is { Value: Ref current } job && traits.Any(t => t.Uid == current.Uid) ? job : null;

    private static string? TraitRefusal(HxbitHeader header)
    {
        ClassSchema? schema = header.Classes.FirstOrDefault(c => c.Name == TraitClass);
        return schema is null ? "This save has never stored a trait; traits cannot be added to it."
            : !schema.Names.Select(n => n ?? string.Empty).SequenceEqual(TraitFields) ? "The layout of st.UnitTrait differs from what this editor writes (game updated?)."
            : null;
    }

    private static List<UnitUpgrade> Upgrades(ObjectRecord unit) =>
        [.. (unit.Get<List<object?>>("upgrades") ?? []).OfType<Dictionary<string, object?>>()
            .Select(d => new UnitUpgrade(d.GetValueOrDefault("a") as string ?? "?", d.GetValueOrDefault("base") is true, d.GetValueOrDefault("v") is int v ? v : 0))];

    private static Dictionary<string, int> SkillLevels(ObjectRecord unit) =>
        (unit.Get<List<MapEntry>>("skillLevels") ?? []).Where(e => e.Key is string && e.Value is int).ToDictionary(e => (string)e.Key!, e => (int)e.Value!);

    /// <summary>Its <c>base</c>, which holds the class <c>kind</c> in newer saves; null for older ones, which keep it on the unit.</summary>
    private static ObjectRecord? ClassBase(SaveGraph graph, ObjectRecord unit) =>
        unit.Field("level") is not null ? null : ClassData(graph, unit).Select(d => graph.Follow(d, "base")).FirstOrDefault(b => b is not null);

    private static ObjectRecord? ProgressOf(SaveGraph graph, ObjectRecord unit) => graph.Follow(ClassBase(graph, unit), "_progress");
}
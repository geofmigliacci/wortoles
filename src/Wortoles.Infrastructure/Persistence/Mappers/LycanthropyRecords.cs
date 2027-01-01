using Wortoles.Domain;
using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>
/// What makes a unit a lycanthrope, besides its trait (<see cref="UnitMapper"/> writes that one): a gene among its <c>status</c> and, in its
/// <c>UnitClassesData</c>, the class it turns into. An injection is one more <c>status</c>.
/// </summary>
internal static class LycanthropyRecords
{
    /// <summary>The gene behind each form.</summary>
    private static readonly Dictionary<string, string> Genes = new()
    {
        ["Werewolf"] = "WerewolfGeneGamma",
        ["WerewolfBear"] = "WerewolfGeneBeta",
    };

    private static readonly string[] StatusFields = ["unit", "kind", "count", "tempCount", "sources", "cancelCount"];
    private static readonly string[] FormFields = ["unit", "kind"];

    /// <summary>Whether the objects of a lycanthrope are laid out as this editor writes them. A save that never held a lycanthrope does not describe them at all.</summary>
    public static bool IsKnown(HxbitHeader header) =>
        header.Classes.FirstOrDefault(c => c.Name == SaveClasses.Status)?.Names.SequenceEqual(StatusFields) == true
        && header.Classes.FirstOrDefault(c => c.Name == SaveClasses.LycanthropeData)?.Names.SequenceEqual(FormFields) == true;

    /// <summary>Where the save says what the unit turns into; null when it has no such place.</summary>
    public static FieldSpan? FormField(SaveGraph graph, ObjectRecord unit) =>
        unit.Field("status") is { Value: List<object?> }
            ? UnitMapper.ClassData(graph, unit).Select(d => d.Field("werewolf")).FirstOrDefault(f => f is not null)
            : null;

    /// <summary>The injections among the unit's statuses; the game leaves one at most.</summary>
    public static List<ObjectRecord> Injections(SaveGraph graph, ObjectRecord unit, GameCatalog catalog) =>
        [.. graph.FollowAll(unit, "status").Where(s => catalog.LycanthropeInjections.Any(i => i.SkillId == s.Get<string>("kind")))];

    public static void Write(SaveContext save, GameCatalog catalog, EditPlan plan, ObjectRecord o, Unit unit, List<ByteRange> gone, List<(int Uid, string Class)> added)
    {
        SaveGraph graph = save.Graph;
        if (!unit.Stored.HasFlag(UnitField.Lycanthropy) || FormField(graph, o) is not { } field)
        {
            return;
        }

        ObjectRecord? form = graph.Follow(field.Value);
        List<ObjectRecord> injections = Injections(graph, o, catalog);
        bool sameForm = form?.Get<string>("kind") == unit.Lycanthropy.Form;
        bool sameInjection = form is null ? unit.Lycanthropy.Injection is null : injections.FirstOrDefault()?.Get<string>("kind") == unit.Lycanthropy.Injection;
        if (sameForm && sameInjection)
        {
            return;
        }

        List<ObjectRecord> cut = [];
        List<byte[]> items = [];
        if (!sameForm)
        {
            List<ObjectRecord> genes = [.. graph.FollowAll(o, "status").Where(s => Genes.ContainsValue(s.Get<string>("kind") ?? string.Empty))];
            Replace(genes, unit.Lycanthropy.Form is { } wanted ? Genes[wanted] : null, unit.Lycanthropy.Uids.Status);
        }

        if (!sameInjection)
        {
            Replace(injections, unit.Lycanthropy.Injection, unit.Lycanthropy.InjectionUid);
        }

        List<ByteRange> ranges = [.. cut.Select(r => r.Range)];
        if (form is not null && unit.Lycanthropy.Form is null)
        {
            ranges.Add(form.Range);
        }

        if (graph.WouldDangle([.. ranges]))
        {
            throw new NotSupportedException("The rest of the save uses this fighter's lycanthropy or injection, so it cannot be removed.");
        }

        UnitRecords.EditList(save, plan, o.Field("status")!, s => s is Ref r && cut.Any(c => c.Uid == r.Uid), [.. items]);
        gone.AddRange(ranges);
        if (sameForm)
        {
            return;
        }

        if (unit.Lycanthropy.Form is not { } kind)
        {
            plan.Set(field, [0]);
        }
        else if (form is not null)
        {
            plan.Set(form.Field("kind")!, EditPlan.WStr(kind));
        }
        else
        {
            plan.Set(field, FormBytes(save, unit, added));
        }

        // Renames the status that is there, adds one, or takes it away.
        void Replace(List<ObjectRecord> old, string? status, int uid)
        {
            if (status is null)
            {
                cut.AddRange(old);
            }
            else if (old.Count > 0)
            {
                plan.Set(old[0].Field("kind")!, EditPlan.WStr(status));
            }
            else
            {
                items.Add(StatusBytes(save, unit, uid, status, added));
            }
        }
    }

    /// <summary>The gene and the injection of a fighter the save does not have yet; nothing when it is no lycanthrope.</summary>
    internal static IEnumerable<byte[]> NewStatuses(SaveContext save, Unit unit, List<(int Uid, string Class)> added)
    {
        if (unit.Lycanthropy.Form is { } form)
        {
            yield return StatusBytes(save, unit, unit.Lycanthropy.Uids.Status, Genes[form], added);
        }

        if (unit.Lycanthropy.Injection is { } injection)
        {
            yield return StatusBytes(save, unit, unit.Lycanthropy.InjectionUid, injection, added);
        }
    }

    /// <summary>The class a lycanthrope turns into.</summary>
    internal static byte[] FormBytes(SaveContext save, Unit unit, List<(int Uid, string Class)> added) =>
    [
        .. UnitRecords.Head(save, added, unit.Lycanthropy.Uids.Form, SaveClasses.LycanthropeData),
        .. EditPlan.WInt(unit.Uid),
        .. EditPlan.WStr(unit.Lycanthropy.Form!),
    ];

    /// <summary>A gene or an injection, as the game creates both.</summary>
    private static byte[] StatusBytes(SaveContext save, Unit unit, int uid, string kind, List<(int Uid, string Class)> added) =>
    [
        .. UnitRecords.Head(save, added, uid, SaveClasses.Status),
        .. EditPlan.WInt(unit.Uid),
        .. EditPlan.WStr(kind),
        1, 0, 1, 1, // count = 1, tempCount = 0, no sources, cancelCount = 1
    ];
}
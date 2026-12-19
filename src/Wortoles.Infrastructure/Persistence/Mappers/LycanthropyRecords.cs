using Wortoles.Domain.Units;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>
/// What makes a unit a lycanthrope, besides its trait (<see cref="UnitMapper"/> writes that one): a gene among its <c>status</c> and, in its
/// <c>UnitClassesData</c>, the class it turns into.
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

    /// <summary>Whether the objects of a lycanthrope are laid out as this editor writes them.</summary>
    public static bool IsKnown(HxbitHeader header) =>
        header.Classes.FirstOrDefault(c => c.Name == SaveClasses.Status)?.Names.SequenceEqual(StatusFields) == true
        && header.Classes.FirstOrDefault(c => c.Name == SaveClasses.LycanthropeData)?.Names.SequenceEqual(FormFields) == true;

    /// <summary>Where the save says what the unit turns into; null when it has no such place.</summary>
    public static FieldSpan? FormField(SaveGraph graph, ObjectRecord unit) =>
        unit.Field("status") is { Value: List<object?> }
            ? UnitMapper.ClassData(graph, unit).Select(d => d.Field("werewolf")).FirstOrDefault(f => f is not null)
            : null;

    public static void Write(SaveContext save, EditPlan plan, ObjectRecord o, Unit unit, List<ByteRange> gone, List<(int Uid, string Class)> added)
    {
        SaveGraph graph = save.Graph;
        if (!unit.Stored.HasFlag(UnitField.Lycanthropy) || FormField(graph, o) is not { } field)
        {
            return;
        }

        ObjectRecord? form = graph.Follow(field.Value);
        if (form?.Get<string>("kind") == unit.LycanthropeForm)
        {
            return;
        }

        FieldSpan status = o.Field("status")!;
        List<ObjectRecord> genes = [.. graph.FollowAll(o, "status").Where(s => Genes.ContainsValue(s.Get<string>("kind") ?? string.Empty))];
        if (unit.LycanthropeForm is not { } wanted)
        {
            List<ByteRange> cut = [.. genes.Append(form!).Select(r => r.Range)];
            if (graph.WouldDangle([.. cut]))
            {
                throw new NotSupportedException("The rest of the save uses this fighter's lycanthropy, so it cannot be removed.");
            }

            UnitRecords.Cut(save, plan, status, s => s is Ref r && genes.Any(g => g.Uid == r.Uid));
            plan.Set(field, [0]);
            gone.AddRange(cut);
            return;
        }

        if (genes.Count > 0)
        {
            plan.Set(genes[0].Field("kind")!, EditPlan.WStr(Genes[wanted]));
        }
        else
        {
            UnitRecords.Append(save, plan, status, [StatusBytes(save, unit, added)]);
        }

        if (form is not null)
        {
            plan.Set(form.Field("kind")!, EditPlan.WStr(wanted));
        }
        else
        {
            plan.Set(field, FormBytes(save, unit, added));
        }
    }

    /// <summary>The gene of a lycanthrope.</summary>
    internal static byte[] StatusBytes(SaveContext save, Unit unit, List<(int Uid, string Class)> added) =>
    [
        .. UnitRecords.Head(save, added, unit.LycanthropeUids.Status, SaveClasses.Status),
        .. EditPlan.WInt(unit.Uid),
        .. EditPlan.WStr(Genes[unit.LycanthropeForm!]),
        1, 0, 1, 1, // count = 1, tempCount = 0, no sources, cancelCount = 1
    ];

    /// <summary>The class a lycanthrope turns into.</summary>
    internal static byte[] FormBytes(SaveContext save, Unit unit, List<(int Uid, string Class)> added) =>
    [
        .. UnitRecords.Head(save, added, unit.LycanthropeUids.Form, SaveClasses.LycanthropeData),
        .. EditPlan.WInt(unit.Uid),
        .. EditPlan.WStr(unit.LycanthropeForm!),
    ];
}
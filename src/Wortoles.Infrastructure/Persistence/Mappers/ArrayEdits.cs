using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Edits to the arrays of a save: items taken out and added, with the count that goes before them.</summary>
internal static class ArrayEdits
{
    /// <summary>Adds items at the end of an array field.</summary>
    public static void Append(SaveContext save, EditPlan plan, FieldSpan array, byte[][] items) => EditList(save, plan, array, _ => false, items);

    /// <summary>Takes items out of an array of objects.</summary>
    public static void Cut(SaveContext save, EditPlan plan, FieldSpan array, Predicate<object?> drop) => EditList(save, plan, array, drop, []);

    /// <summary>Takes items out of an array of objects and adds others at its end, leaving the bytes of those that stay to other edits.</summary>
    public static void EditList(SaveContext save, EditPlan plan, FieldSpan array, Predicate<object?> drop, byte[][] items)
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
}
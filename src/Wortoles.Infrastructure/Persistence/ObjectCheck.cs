using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence.Mappers;

namespace Wortoles.Infrastructure.Persistence;

/// <summary>
/// The written file must hold the old objects (minus the removed ones) plus the added ones, each of the class it was meant to be and where
/// the edits say it should be.
/// </summary>
internal static class ObjectCheck
{
    public static void Verify(WalkResult before, WalkResult after, EditPlan plan, IReadOnlyList<ObjectDelta> deltas)
    {
        Dictionary<int, ObjectRecord> olds = before.Objects.ToDictionary(o => o.Uid);
        List<ByteRange> removed = [.. deltas.SelectMany(d => d.Removed)];
        Dictionary<int, string> added = deltas.SelectMany(d => d.Added).ToDictionary(a => a.Uid, a => a.Class);
        HashSet<int> gone = before.Objects
            .Where(o => removed.Any(r => r.Contains(o.Range)))
            .Select(o => o.Uid)
            .ToHashSet();
        if (after.Objects.Count != before.Objects.Count - gone.Count + added.Count)
        {
            throw new InvalidDataException("Verify: object count is not what the edits imply.");
        }

        foreach (ObjectRecord n in after.Objects)
        {
            if (added.TryGetValue(n.Uid, out string? cls))
            {
                if (n.Class != cls)
                {
                    throw new InvalidDataException($"Verify: added object {n.Uid} read back as {n.Class}.");
                }

                continue;
            }

            if (!olds.TryGetValue(n.Uid, out ObjectRecord? o) || o.Class != n.Class || gone.Contains(n.Uid))
            {
                throw new InvalidDataException($"Verify: object {n.Uid} changed class or is new.");
            }

            if (n.Begin != plan.Shift(o.Begin) && !plan.Edits.Any(e => e.Offset <= o.Begin && o.Begin < e.Offset + e.OldLength))
            {
                throw new InvalidDataException($"Verify: object {n.Uid} moved unexpectedly.");
            }
        }
    }
}
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>The party's camp, as the save writes it: who stands where. Entries are written and taken out in one layout, which <see cref="IsKnown"/> checks.</summary>
internal static class CampRecords
{
    private static readonly string[] Fields = ["content", "gridX", "gridY", "gridZ", "rotation", "slotIdx"];

    /// <summary>Whether the camp's entries are laid out as this editor writes them.</summary>
    public static bool IsKnown(HxbitHeader header) =>
        header.Classes.FirstOrDefault(c => c.Name == "st.player.Camp") is { } camp
        && camp.Types[Array.IndexOf(camp.Names, "entries")]?.Inner?.Fields?.Select(f => f.Name).SequenceEqual(Fields) == true;

    /// <summary>Gives each of <paramref name="uids"/> a place in the camp.</summary>
    public static void Append(SaveContext save, EditPlan plan, FieldSpan camp, byte[][] uids) =>
        ArrayEdits.Append(save, plan, camp, [.. Spots(camp).Take(uids.Length).Zip(uids, Entry)]);

    /// <summary>Takes units out of the camp. Its entries are read as <see cref="Entry"/> writes them.</summary>
    public static void Cut(SaveContext save, EditPlan plan, FieldSpan camp, IReadOnlySet<int> leaving)
    {
        int cut = 0;
        foreach (BackRef mention in save.Graph.Walk.BackRefs.Where(b => leaving.Contains(b.Uid) && camp.Range.Contains(b.At)))
        {
            if (save.Body[mention.At - 2] != 2 || save.Body[mention.At - 1] != 1)
            {
                continue; // named by something else in the camp
            }

            int end = mention.At + mention.Length;
            for (int i = 1; i < Fields.Length; i++)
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

    private static byte[] Entry((int X, int Y) spot, byte[] uid) =>
        [2, 1, .. uid, .. EditPlan.WInt(spot.X), .. EditPlan.WInt(spot.Y), 0, 0, .. EditPlan.WInt(-1)]; // content = Unit(uid), gridZ, rotation, no slot

    /// <summary>Places in the camp, away from what is there as long as there is room.</summary>
    private static IEnumerable<(int X, int Y)> Spots(FieldSpan camp)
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
}
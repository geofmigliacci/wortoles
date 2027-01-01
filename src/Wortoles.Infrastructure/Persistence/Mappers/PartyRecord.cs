using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Where the save keeps the party. <paramref name="Order"/> is the order shown in game; null when the save has none.</summary>
internal sealed record PartyRecord(ObjectRecord Host, int ClassManager, FieldSpan Units, FieldSpan Lasting, FieldSpan Camp, FieldSpan? Order)
{
    /// <summary>Null when something is missing or stored in another way.</summary>
    public static PartyRecord? Find(SaveContext save)
    {
        SaveGraph graph = save.Graph;
        if (graph.OfClass(SaveClasses.Player).FirstOrDefault() is not { } host
            || host.Field("allUnits") is not { Value: List<object?> { Count: > 0 } members } units
            || graph.OfClass(SaveClasses.GameState).FirstOrDefault()?.Field("persistStates") is not { Value: List<object?> } lasting
            || graph.OfClass("st.player.Camp").FirstOrDefault()?.Field("entries") is not { Value: List<object?> } camp
            || !CampRecords.IsKnown(graph.Walk.Header)
            || graph.Follow(members[0])?.Get<List<MapEntry>>("systemData")?.Where(e => graph.Follow(e.Value)?.Class == SaveClasses.UnitClassesData)
                .Select(e => e.Key).FirstOrDefault() is not Ref manager)
        {
            return null;
        }

        if (host.Field("uiPrefs") is not { Value: Dictionary<string, object?> prefs } ui || prefs.GetValueOrDefault("orderedUnits") is not List<object?> shown)
        {
            return new PartyRecord(host, manager.Uid, units, lasting, camp, null);
        }

        return prefs.Keys.Last() == "orderedUnits" && OrderStart(save, ui, shown) is { } start
            ? new PartyRecord(host, manager.Uid, units, lasting, camp, new FieldSpan(start, ui.End, shown))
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
}
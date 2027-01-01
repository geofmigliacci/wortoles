using Wortoles.Domain;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Who leaves the party: taken off every list of the <see cref="PartyRecord"/>.</summary>
internal static class UnitRemover
{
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
        PartyRecord party = PartyRecord.Find(save) ?? throw new NotSupportedException(UnitWriter.Refusal(save));
        EditPlan plan = new();
        bool Leaves(object? item) => item is Ref r && leaving.Contains(r.Uid);
        ArrayEdits.Cut(save, plan, party.Units, Leaves);
        ArrayEdits.Cut(save, plan, party.Lasting, Leaves);
        if (party.Order is { } order)
        {
            ArrayEdits.Cut(save, plan, order, Leaves);
        }

        if (graph.OfClass("st.player.GoalManager").FirstOrDefault()?.Field("goals") is { Value: List<object?> } goals)
        {
            ArrayEdits.Cut(save, plan, goals, goal => Leaves(graph.Follow(graph.Follow(goal), "def")?.Field("unit")?.Value));
        }

        CampRecords.Cut(save, plan, party.Camp, leaving);
        return plan;
    }
}
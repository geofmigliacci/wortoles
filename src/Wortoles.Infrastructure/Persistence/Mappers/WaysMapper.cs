using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;
using Wortoles.Domain.Ways;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Each player's Ways (<c>pathInfo</c>) and challenge counters (<c>counters</c>).</summary>
internal sealed class WaysMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        foreach (Player player in campaign.Players.Where(p => p.ProgressUid is not null))
        {
            ObjectRecord o = save.Graph[player.ProgressUid!.Value];
            Dictionary<string, AnonRecord> paths = Entries(save, o, "path", "pathInfo", "path");
            Dictionary<string, AnonRecord> counters = Entries(save, o, "counter", "counters", "id");
            List<PlayerWay> ways = [];
            foreach (Way def in campaign.Catalog.Ways)
            {
                if (!paths.TryGetValue(def.Id, out AnonRecord? a))
                {
                    continue;
                }

                PlayerWay way = new(player, campaign.Catalog, def, Int(a, "level"), Int(a, "xp"), a.Fields["completed"].Value is true);
                way.Challenges = [.. def.Challenges.Select(c => counters.TryGetValue(c.Id, out AnonRecord? counter)
                    ? new PlayerChallenge(way, c, Int(counter, "current"), Int(counter, "total"))
                    : new PlayerChallenge(way, c, null, 0))];
                ways.Add(way);
            }

            player.Ways = ways;
        }
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        foreach (Player player in campaign.Players.Where(p => p.Ways.Count > 0))
        {
            ObjectRecord o = save.Graph[player.ProgressUid!.Value];
            Dictionary<string, AnonRecord> paths = Entries(save, o, "path", "pathInfo", "path");
            Dictionary<string, AnonRecord> counters = Entries(save, o, "counter", "counters", "id");
            foreach (PlayerWay way in player.Ways)
            {
                AnonRecord a = paths[way.Id];
                Set(plan, a, "level", way.Level);
                Set(plan, a, "xp", way.Xp);
                if (a.Fields["completed"].Value is true != way.Completed)
                {
                    plan.Set(a.Fields["completed"], [way.Completed ? (byte)1 : (byte)0]);
                }

                foreach (PlayerChallenge challenge in way.Challenges.Where(c => c.HasCounter))
                {
                    Set(plan, counters[challenge.Challenge.Id], "current", challenge.Current);
                    Set(plan, counters[challenge.Challenge.Id], "total", challenge.Total);
                }
            }
        }

        return ObjectDelta.Empty;
    }

    private static Dictionary<string, AnonRecord> Entries(SaveContext save, ObjectRecord player, string shape, string field, string key)
    {
        Dictionary<string, AnonRecord> entries = [];
        foreach (AnonRecord a in save.Graph.AnonIn(shape, player.Field(field)!))
        {
            _ = entries.TryAdd((string)a.Fields[key].Value!, a);
        }

        return entries;
    }

    private static int Int(AnonRecord record, string field) => (int)record.Fields[field].Value!;

    private static void Set(EditPlan plan, AnonRecord record, string field, int value)
    {
        if (Int(record, field) != value)
        {
            plan.SetInt(record.Fields[field], value);
        }
    }
}
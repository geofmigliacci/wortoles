using Wortoles.Domain;
using Wortoles.Domain.Players;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Persistence.Mappers;

/// <summary>Who plays (<c>ent.Player</c>) and the knowledge each learned (<c>learntMeta</c>).</summary>
internal sealed class PlayerMapper : ISaveMapper
{
    public void Read(SaveContext save, Campaign campaign)
    {
        // The one st.GameState.player points at is the host.
        ObjectRecord? state = save.Graph.OfClass(SaveClasses.GameState).FirstOrDefault();
        int host = state?.Get<Ref?>("player")?.Uid ?? -1;
        campaign.SimDifficulty = state?.Get<Dictionary<string, object?>>("options")?.GetValueOrDefault("difficultySim") as int? ?? 0;
        List<Player> players = [];
        foreach (ObjectRecord o in save.Graph.OfClass(SaveClasses.Player))
        {
            players.Add(new Player(o.Uid, Name(o, players.Count), o.Uid == host));
        }

        players = [.. players.OrderByDescending(p => p.IsHost)];
        foreach (ObjectRecord progress in save.Progress)
        {
            // Nothing in the save says whose progress this is. ponytail: the first is the host's, any other is listed on its own.
            Player? player = players.FirstOrDefault(p => p.PlayerUid == progress.Uid) ?? players.FirstOrDefault(p => p.IsHost && p.ProgressUid is null);
            if (player is null)
            {
                player = new Player(progress.Uid, Name(progress, players.Count), false);
                players.Add(player);
            }

            player.ProgressUid = progress.Uid;
            if (progress.Field("learntMeta") is not null)
            {
                player.LoadKnowledge(progress.Strings("learntMeta"));
            }
        }

        campaign.Players = players;
    }

    public ObjectDelta Write(SaveContext save, Campaign campaign, EditPlan plan)
    {
        foreach (Player player in campaign.Players.Where(p => p.HasKnowledge))
        {
            ObjectRecord o = save.Graph[player.ProgressUid!.Value];
            if (!o.Strings("learntMeta").SequenceEqual(player.Learnt))
            {
                plan.Set(o.Field("learntMeta")!, EditPlan.WStrings(player.Learnt));
            }
        }

        return ObjectDelta.Empty;
    }

    private static string Name(ObjectRecord o, int index) => o.Get<string>("name") is { Length: > 0 } name ? name : $"Player {index + 1}";
}
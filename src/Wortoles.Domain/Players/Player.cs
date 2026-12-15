using Wortoles.Domain.Chests;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.Ways;

namespace Wortoles.Domain.Players;

/// <summary>
/// One player of a save (more than one in coop) and their chest. Ways, Compendium and learned knowledge are progress the save keeps apart from the
/// player: the game writes one, which is the host's.
/// </summary>
public sealed class Player : IPlayerScoped
{
    private List<string> learnt = [];

    internal Player(int uid, string name, bool isHost)
    {
        PlayerUid = uid;
        Name = name;
        IsHost = isHost;
    }

    public int PlayerUid { get; }
    public string Name { get; }
    public bool IsHost { get; }

    /// <summary>Null for a player without one.</summary>
    public Chest? Chest { get; internal set; }

    /// <summary>The player's Ways; empty for saves that predate them.</summary>
    public IReadOnlyList<PlayerWay> Ways { get; internal set; } = [];

    /// <summary>Null for saves that predate it.</summary>
    public PlayerCompendium? Compendium { get; internal set; }

    /// <summary>Every knowledge learned, from any Way or the Compendium, in the order learned.</summary>
    public IReadOnlyList<string> Learnt => learnt;

    /// <summary>The save object holding this player's Ways, Compendium and knowledge; null for a player without one.</summary>
    internal int? ProgressUid { get; set; }

    /// <summary>Whether the save keeps a learned-knowledge list for this player.</summary>
    internal bool HasKnowledge { get; private set; }

    internal void LoadKnowledge(IEnumerable<string> ids)
    {
        learnt = [.. ids];
        HasKnowledge = true;
    }

    /// <summary>
    /// Replaces the learned knowledge. The Compendium follows: what is newly learned is Learned there, what is forgotten goes back to Unlocked.
    /// Which knowledge may be learned is for <see cref="Way.Learn"/> to say.
    /// </summary>
    internal void SetLearnt(IReadOnlyList<string> ids)
    {
        if (!HasKnowledge)
        {
            throw new KeyNotFoundException($"Player {PlayerUid} has no Ways.");
        }

        if (ids.Any(string.IsNullOrWhiteSpace) || ids.Distinct().Count() != ids.Count)
        {
            throw new ArgumentException("Knowledge ids must be unique.", nameof(ids));
        }

        List<string> before = learnt;
        learnt = [.. ids];
        foreach (string id in ids.Except(before))
        {
            Compendium?.Store(id, RecipeState.Learned);
        }

        foreach (string id in before.Except(ids))
        {
            Compendium?.Store(id, RecipeState.Unlocked);
        }
    }

    /// <summary>Keeps the learned list in step with a knowledge recipe set in the Compendium.</summary>
    internal void Remember(string id, bool learned)
    {
        if (!HasKnowledge)
        {
            return;
        }

        if (learned && !learnt.Contains(id))
        {
            learnt.Add(id);
        }
        else if (!learned)
        {
            _ = learnt.Remove(id);
        }
    }
}
namespace Wortoles.Domain.Wallet;

/// <summary>The party's counters.</summary>
public sealed class PartyWallet
{
    private readonly Campaign campaign;
    private readonly List<Resource> resources = [];
    private readonly Dictionary<Resource, int> newUids = [];

    internal PartyWallet(Campaign campaign) => this.campaign = campaign;

    /// <summary>The counters the save holds, then the ones being added.</summary>
    public IReadOnlyList<Resource> Resources => resources;

    /// <summary>Whether <see cref="Add"/> works on this save.</summary>
    public bool CanAdd { get; internal set; }

    public Resource? Find(string kind) => resources.FirstOrDefault(r => r.Kind == kind);

    /// <summary>
    /// Gives the wallet a resource it has no entry for yet: the game only creates an entry once it first gets some, so a save that never had
    /// Knowledge has none. Asking again for the same kind replaces the amount.
    /// </summary>
    public Resource Add(string kind, int count)
    {
        if (!CanAdd)
        {
            throw new NotSupportedException("This save's wallet cannot be extended by this editor.");
        }

        if (!WalletRules.Kinds.Contains(kind) || WalletRules.Hidden.Contains(kind))
        {
            throw new ArgumentException($"{kind} is not a resource the editor offers.", nameof(kind));
        }

        Resource? held = Find(kind);
        if (held is { IsNew: false })
        {
            throw new InvalidOperationException($"The wallet already has {kind}; set it instead.");
        }

        if (count < 1 || count > WalletRules.MaxCount)
        {
            throw new ArgumentOutOfRangeException(nameof(count), $"1..{WalletRules.MaxCount}");
        }

        if (held is not null)
        {
            held.Count = count;
            return held;
        }

        Resource added = new(kind, count, isNew: true);
        newUids[added] = campaign.NewUid();
        resources.Add(added);
        return added;
    }

    /// <summary>Takes back a resource that was being added; the ones the save holds stay.</summary>
    public void Remove(string kind)
    {
        if (Find(kind) is { IsNew: true } added)
        {
            _ = resources.Remove(added);
            _ = newUids.Remove(added);
        }
    }

    internal int UidOf(Resource added) => newUids[added];

    internal void Load(string kind, int count) => resources.Add(new Resource(kind, count, isNew: false));
}
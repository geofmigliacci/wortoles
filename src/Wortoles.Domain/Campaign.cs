using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;
using Wortoles.Domain.Units;
using Wortoles.Domain.Wallet;

namespace Wortoles.Domain;

/// <summary>
/// Everything a save holds that can be edited, as business objects. Change them freely (each one refuses what the game or the save cannot hold);
/// the document they came from writes whatever differs from the save.
/// </summary>
public sealed class Campaign
{
    private int nextUid;

    internal Campaign(GameCatalog catalog, int firstFreeUid)
    {
        Catalog = catalog;
        nextUid = firstFreeUid;
        Wallet = new PartyWallet(this);
    }

    /// <summary>Every player of the save, the host first.</summary>
    public IReadOnlyList<Player> Players { get; internal set; } = [];

    /// <summary>The player who hosts the game: the first of <see cref="Players"/>.</summary>
    public Player Host => Players[0];

    /// <summary>Every unit of the save; <see cref="Unit.InParty"/> marks the party's.</summary>
    public IReadOnlyList<Unit> Units { get; internal set; } = [];

    /// <summary>The campaign's management difficulty (<c>difficultySim</c>), 0 the easiest.</summary>
    public int SimDifficulty { get; internal set; }

    public PartyWallet Wallet { get; }

    internal GameCatalog Catalog { get; }

    /// <summary>The uid for a new object; the one place they are handed out.</summary>
    internal int NewUid() => nextUid++;
}
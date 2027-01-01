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

    /// <summary>Why fighters cannot be added to or removed from this save; null when they can.</summary>
    public string? WhyNotChangeParty { get; internal set; } = "This save has no party.";

    internal GameCatalog Catalog { get; }

    /// <summary>Whether a fighter of this save can be made a lycanthrope.</summary>
    internal bool KeepsLycanthropy { get; set; }

    /// <summary>
    /// Adds a fighter or an animal to the party: level 1, with the class's first starting skill, its starting gear and the trait the game ties to it.
    /// <paramref name="unitClass"/> is one of <see cref="GameCatalog.Recruits"/>. Without a <paramref name="name"/> the newcomer gets the class's, however long;
    /// any other follows <see cref="UnitRules.NameProblem"/>.
    /// </summary>
    public Unit AddFighter(UnitClass unitClass, string? name, bool woman)
    {
        if (name is not null && UnitRules.NameProblem(name) is { } problem)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        if (Catalog.Recruits.All(c => c.Id != unitClass.Id))
        {
            throw new ArgumentException($"{unitClass.Id} cannot join the party.", nameof(unitClass));
        }

        if (WhyNotChangeParty is not null)
        {
            throw new NotSupportedException(WhyNotChangeParty);
        }

        Unit unit = UnitFactory.Create(this, unitClass, name ?? unitClass.Name, woman, Units[0].TraitRefusal);
        Units = [.. Units, unit];
        return unit;
    }

    /// <summary>Why <paramref name="unit"/> cannot be removed from the party; null when it can.</summary>
    public string? WhyNotRemove(Unit unit)
    {
        if (WhyNotChangeParty is not null)
        {
            return WhyNotChangeParty;
        }

        if (!unit.InParty || !Units.Contains(unit))
        {
            return $"{unit.Name} is not in the party.";
        }

        Unit[] others = [.. Units.Where(u => u.InParty && u != unit)];
        if (others.All(u => u.UnitClass is not { } c || Catalog.WeaponClassOf(c) is null))
        {
            return "The party needs at least one fighter who is not an animal.";
        }

        if (others.FirstOrDefault(u => u.MountUid == unit.Uid) is { } rider)
        {
            return $"{rider.Name} rides {unit.Name}. Give {rider.Name} another mount in Wartales first.";
        }

        return null;
    }

    /// <summary>Takes a fighter or an animal out of the party for good, with what it wears.</summary>
    public void RemoveFighter(Unit unit)
    {
        if (WhyNotRemove(unit) is { } why)
        {
            throw new NotSupportedException(why);
        }

        Units = [.. Units.Where(u => u != unit)];
    }

    /// <summary>The uid for a new object; the one place they are handed out.</summary>
    internal int NewUid() => nextUid++;
}
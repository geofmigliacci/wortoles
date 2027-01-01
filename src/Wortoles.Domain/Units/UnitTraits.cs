using System.Collections;

using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>The traits of a unit, and its professions: the current one is a trait too.</summary>
public sealed class UnitTraits : IReadOnlyList<UnitTrait>
{
    private readonly Unit unit;
    private readonly Campaign campaign;
    private readonly List<UnitTrait> traits = [];
    private readonly List<UnitJob> jobs = [];

    internal UnitTraits(Unit unit, Campaign campaign)
    {
        this.unit = unit;
        this.campaign = campaign;
    }

    public int Count => traits.Count;

    /// <summary>The unit's current profession, one of its traits; null without one.</summary>
    public UnitTrait? Job { get; private set; }

    /// <summary>Whether the save keeps the unit's professions, so that one can be given (<see cref="SetJob"/>).</summary>
    public bool CanHaveJobs { get; private set; }

    /// <summary>Every profession the unit has practised, the current one included; empty when the save does not keep them.</summary>
    public IReadOnlyList<UnitJob> Jobs => jobs;

    public UnitTrait this[int index] => traits[index];

    public IEnumerator<UnitTrait> GetEnumerator() => traits.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public UnitTrait Add(string kind, int level = 0, int xp = 0)
    {
        if (string.IsNullOrWhiteSpace(kind) || level is < 0 or > 20 || xp is < 0 or > 1_000_000 || traits.Any(t => t.Kind == kind))
        {
            throw new ArgumentException("Traits must be unique, with a level of 0..20.", nameof(kind));
        }

        unit.Require(UnitField.Traits, "traits");
        Trait? def = campaign.Catalog.FindTrait(kind);
        if (def is not null && WhyNotAdd(def) is { } why)
        {
            throw new NotSupportedException(why);
        }

        return Append(kind, level, xp, def);
    }

    public void Remove(UnitTrait trait)
    {
        if (trait.IsPinned)
        {
            throw new NotSupportedException("This trait holds the only copy of data the rest of the save uses (a relationship holds the other character), so it cannot be removed.");
        }

        if (!traits.Remove(trait))
        {
            throw new ArgumentException("The trait does not belong to the unit.", nameof(trait));
        }

        if (trait == Job)
        {
            Job = null;
        }

        if (trait.Kind == Lycanthropy.TraitId)
        {
            unit.Lycanthropy.Cure();
        }
    }

    /// <summary>
    /// Gives the unit the profession <paramref name="kind"/>, or changes to it, as the game does: the unit keeps its level in each profession,
    /// and only the current one is a trait. A profession met before comes back at its level; a new one starts at 1.
    /// </summary>
    public void SetJob(string kind)
    {
        Trait def = campaign.Catalog.FindTrait(kind) is { IsJob: true } d ? d : throw new ArgumentException($"{kind} is not a profession.", nameof(kind));
        if (Job?.Kind == kind)
        {
            return;
        }

        if (!CanHaveJobs)
        {
            throw new NotSupportedException("This save does not keep professions.");
        }

        unit.Require(UnitField.Traits, "traits");
        UnitTrait? trait = traits.FirstOrDefault(t => t.Kind == kind);
        if (trait is null && unit.TraitRefusal is not null)
        {
            throw new NotSupportedException(unit.TraitRefusal);
        }

        if (Job is { } old)
        {
            Remove(old); // refused, with nothing changed, when the rest of the save holds on to it
        }

        UnitJob job = jobs.FirstOrDefault(j => j.Kind == kind) ?? new UnitJob(this, kind, 1, def);
        if (!jobs.Contains(job))
        {
            jobs.Add(job);
        }

        if (trait is null)
        {
            trait = Append(kind, 0, 0, def);
        }

        trait.Level = job.Level;
        Job = trait;
    }

    /// <summary>Whether the game gives <paramref name="trait"/> to this kind of unit: a war horse gets the horse traits and no other.</summary>
    public bool Suits(Trait trait) => trait.HorseOnly == unit.IsMount;

    /// <summary>Why <paramref name="trait"/> cannot go on this unit, or null when it can.</summary>
    public string? WhyNotAdd(Trait trait)
    {
        if (trait.IsJob)
        {
            return "A profession is given under Professions, not as a trait.";
        }

        if (trait.Id == Lycanthropy.TraitId)
        {
            return "Lycanthropy is chosen on its own tab, not added as a trait.";
        }

        if (!Suits(trait))
        {
            return trait.HorseOnly ? $"Only a war horse can have {trait.Name}." : $"A war horse cannot have {trait.Name}.";
        }

        return UnitRules.TraitProblem(trait, [.. traits.Select(t => t.Kind)], campaign.Catalog.FindTrait);
    }

    /// <summary>Adds a trait without asking the game's rules (<see cref="WhyNotAdd"/>); throws when the save cannot take a new one.</summary>
    internal UnitTrait Append(string kind, int level, int xp, Trait? def)
    {
        if (unit.TraitRefusal is not null)
        {
            throw new NotSupportedException(unit.TraitRefusal);
        }

        UnitTrait trait = new(campaign.NewUid(), kind, level, xp, def);
        traits.Add(trait);
        return trait;
    }

    /// <summary>Called by the mapper, with the traits of the save.</summary>
    internal void Load(IEnumerable<UnitTrait> saved) => traits.AddRange(saved);

    /// <summary>
    /// Called by the mapper after the traits are loaded: <paramref name="jobUid"/> is the trait the save points at as the current profession,
    /// <paramref name="levels"/> null when the save does not keep the unit's professions.
    /// </summary>
    internal void LoadJobs(int? jobUid, IEnumerable<(string Kind, int Level)>? levels)
    {
        Job = traits.FirstOrDefault(t => t.Uid == jobUid);
        CanHaveJobs = levels is not null;
        jobs.AddRange((levels ?? []).Select(l => new UnitJob(this, l.Kind, l.Level, campaign.Catalog.FindTrait(l.Kind))));
    }
}
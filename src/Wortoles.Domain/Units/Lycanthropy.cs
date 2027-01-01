using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>What a unit turns into, with its injection and its mutations. Every unit has one; <see cref="Form"/> is null when it is no lycanthrope.</summary>
public sealed class Lycanthropy
{
    /// <summary>The trait every lycanthrope has, whatever its form.</summary>
    internal const string TraitId = "Werewolf";

    private readonly Unit unit;
    private readonly Campaign campaign;

    internal Lycanthropy(Unit unit, Campaign campaign)
    {
        this.unit = unit;
        this.campaign = campaign;
    }

    /// <summary>The class id of what the unit turns into, one of <see cref="Forms"/>; null when it is no lycanthrope.</summary>
    public string? Form { get; private set; }

    /// <summary>What the unit can be made to turn into; empty when it cannot be a lycanthrope (an animal, someone outside the party).</summary>
    public IReadOnlyList<UnitClass> Forms => unit.Stored.HasFlag(UnitField.Lycanthropy) ? campaign.Catalog.LycanthropeForms : [];

    /// <summary>The skill id of the injection a lycanthrope got, one of <see cref="Injections"/>; null for none.</summary>
    public string? Injection { get; private set; }

    /// <summary>What the unit can be injected with once it is a lycanthrope; empty when it cannot be one.</summary>
    public IReadOnlyList<Item> Injections => Forms.Count == 0 ? [] : campaign.Catalog.LycanthropeInjections;

    /// <summary>The mutations a lycanthrope of this form can get; empty when the unit is none. The unit has those whose skill is in <see cref="Unit.LearntSkills"/>.</summary>
    public IReadOnlyList<Item> Mutations => Form is { } form ? [.. campaign.Catalog.LycanthropeMutations.Where(m => m.ForClasses.Count == 0 || m.ForClasses.Contains(form))] : [];

    /// <summary>The uids of the two objects that make a unit a lycanthrope, for a save that does not have them yet.</summary>
    internal (int Status, int Form) Uids { get; private set; }

    /// <summary>The uid of the injection, for a save that does not have one on this unit yet.</summary>
    internal int InjectionUid { get; private set; }

    /// <summary>Makes the unit a lycanthrope that turns into <paramref name="form"/>, or cures it (null). The trait comes and goes with it, and the cure takes the injection and the mutations away as in the game.</summary>
    public void SetForm(string? form)
    {
        if (form == Form)
        {
            return;
        }

        unit.Require(UnitField.Lycanthropy, "lycanthropy");
        UnitTrait? trait = unit.Traits.FirstOrDefault(t => t.Kind == TraitId);
        if (form is null)
        {
            if (trait is not null)
            {
                unit.Traits.Remove(trait);
            }

            Cure();
            return;
        }

        if (Forms.All(f => f.Id != form))
        {
            throw new ArgumentException($"{form} is not a form of lycanthropy.", nameof(form));
        }

        if (trait is null)
        {
            unit.Require(UnitField.Traits, "traits");
            _ = unit.Traits.Append(TraitId, 0, 0, campaign.Catalog.FindTrait(TraitId));
        }

        Uids = (campaign.NewUid(), campaign.NewUid());
        Form = form;
        ForgetMutations(); // those of the other form
    }

    /// <summary>Gives a lycanthrope an injection in place of the one it had, or takes it away (null).</summary>
    public void SetInjection(string? injection)
    {
        if (injection == Injection)
        {
            return;
        }

        if (Form is null)
        {
            throw new InvalidOperationException("Only a lycanthrope can get an injection.");
        }

        if (injection is not null && Injections.All(i => i.SkillId != injection))
        {
            throw new ArgumentException($"{injection} is not an injection.", nameof(injection));
        }

        InjectionUid = campaign.NewUid();
        Injection = injection;
    }

    /// <summary>Gives a lycanthrope the mutation that teaches <paramref name="skill"/>, or takes it back. The game sets no limit to their number.</summary>
    public void SetMutation(string skill, bool has)
    {
        if (Mutations.All(m => m.SkillId != skill))
        {
            throw new ArgumentException($"{skill} is not a mutation this unit can get.", nameof(skill));
        }

        List<string> learnt = [.. unit.LearntSkills.Where(s => s != skill)];
        if (has)
        {
            learnt.Add(skill);
        }

        unit.SetSkills(learnt);
        unit.Improvements.Sync();
    }

    /// <summary>Called by the mapper for a unit whose save keeps <see cref="UnitField.Lycanthropy"/>.</summary>
    internal void Load(string? form, string? injection) => (Form, Injection) = (form, injection);

    /// <summary>Called when the trait is gone.</summary>
    internal void Cure()
    {
        Form = null;
        Injection = null;
        ForgetMutations();
    }

    /// <summary>Drops the mutations the unit can no longer have.</summary>
    private void ForgetMutations()
    {
        HashSet<string> lost = [.. campaign.Catalog.LycanthropeMutations.Except(Mutations).Select(m => m.SkillId!)];
        if (unit.LearntSkills.Any(lost.Contains))
        {
            unit.SetSkills([.. unit.LearntSkills.Where(s => !lost.Contains(s))]);
            unit.Improvements.Sync();
        }
    }
}
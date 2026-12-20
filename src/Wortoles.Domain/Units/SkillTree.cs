using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>
/// A unit's skill picks as the game's specialization screen offers them: the weapon class, its specializations and one pick per level.
/// Editing is free (no point accounting). The class specialisation skill allows a second pick on one level below its own.
/// A skill that needs another (a pony's level 5 skill follows its level 3 pick) brings it along, and goes when the other goes.
/// </summary>
public sealed class SkillTree
{
    private const string ExtraPick = "ClassSpecialization";

    private readonly Unit unit;
    private readonly GameCatalog data;
    private readonly IReadOnlyList<string> savedSkills;
    private readonly string savedKind;
    private readonly int savedUsedUpgrades;
    private readonly HashSet<string> managed;

    private SkillTree(Unit unit, GameCatalog data, UnitClass weapon, IReadOnlyList<UnitClass> specializations)
    {
        this.unit = unit;
        this.data = data;
        Weapon = weapon;
        Specializations = specializations;
        savedSkills = unit.LearntSkills;
        savedKind = unit.Kind!;
        savedUsedUpgrades = unit.UsedUpgrades;
        Tiers = [.. weapon.Skills.Where(s => s.MinLevel is not null).GroupBy(s => s.MinLevel!.Value).OrderBy(g => g.Key)
            .Select(g => new SkillTier(g.Key, [.. g.Select(s => data.FindSkill(s.Skill)).OfType<Skill>()]))];
        managed = [.. Tiers.SelectMany(t => t.Skills).Select(s => s.Id)];
    }

    /// <summary>The class whose skills are picked.</summary>
    public UnitClass Weapon { get; }

    public IReadOnlyList<UnitClass> Specializations { get; }
    public IReadOnlyList<SkillTier> Tiers { get; }

    /// <summary>The unit has the class specialisation skill and has not used its second pick.</summary>
    public bool HasExtraPick => IsPicked(ExtraPick) && !HasDoubledLevel;

    /// <summary>
    /// The upgrade points spent as the game counts them: a pick at each level above the starting skills, and one for the specialization.
    /// The class specialisation's second pick is free.
    /// </summary>
    public int UsedUpgrades => Tiers.Where(t => t.Level != 0).SelectMany(t => t.Skills).Count(s => IsPicked(s.Id))
        + (data.FindClass(unit.Kind!) is { WeaponType: not null, Tier: > 0 } ? 1 : 0)
        - (IsPicked(ExtraPick) && HasDoubledLevel ? 1 : 0);

    private bool HasDoubledLevel => BelowExtraPick().Any(t => t.Skills.Count(s => IsPicked(s.Id)) > 1);

    /// <summary>The first skill of a specialization that the game data knows, whose icon and text stand for it.</summary>
    public Skill? FirstSkill(UnitClass specialization) => specialization.Skills.Select(s => data.FindSkill(s.Skill)).FirstOrDefault(s => s is not null);

    public bool IsPicked(string skill) => unit.LearntSkills.Contains(skill);

    /// <summary>Picks a skill of the tree (one per level, except the starting skills), or drops it if it is picked.</summary>
    public void Toggle(string skill)
    {
        if (!managed.Contains(skill))
        {
            throw new ArgumentException($"{skill} is not a skill of this class.", nameof(skill));
        }

        HashSet<string> picked = [.. unit.LearntSkills.Where(managed.Contains)];
        if (!picked.Remove(skill))
        {
            Pick(picked, skill);
        }

        if (IsPicked(ExtraPick) && !picked.Contains(ExtraPick))
        {
            DropExtraPicks(picked);
        }

        DropOrphans(picked);
        Apply(picked, unit.Kind!);
    }

    public void Specialize(string specialization)
    {
        if (Specializations.All(s => s.Id != specialization))
        {
            throw new ArgumentException($"{specialization} is not a specialization of this class.", nameof(specialization));
        }

        Apply([.. unit.LearntSkills.Where(managed.Contains)], specialization);
    }

    /// <summary>The tree for a unit's class, or null when the class has no weapon class with skills.</summary>
    internal static SkillTree? Create(Unit unit, GameCatalog data)
    {
        if (unit.UnitClass is not { } current)
        {
            return null;
        }

        // A unit without a weapon type (a pony) has its levelled skills on its own class and no specializations.
        UnitClass? weapon = current.WeaponType is null || current.Tier == 0 ? current : data.Classes.FirstOrDefault(c => c.Tier == 0 && c.WeaponType == current.WeaponType && (c.Flags & 2) != 0);
        if (weapon is null || !weapon.Skills.Any(s => s.MinLevel is not null))
        {
            return null;
        }

        List<UnitClass> specializations = current.WeaponType is null ? [] : [.. data.Classes.Where(c => c.Tier == 1 && c.WeaponType == current.WeaponType && (c.Flags & 32) != 0 && c.Skills.Count > 0).OrderBy(c => c.Id, StringComparer.Ordinal)];
        return new SkillTree(unit, data, weapon, specializations);
    }

    private void Pick(HashSet<string> picked, string skill)
    {
        SkillTier tier = Tiers.First(t => t.Skills.Any(s => s.Id == skill));
        if (tier.Level != 0)
        {
            // A full level drops its last pick; with room for two, the first stays.
            List<string> there = [.. tier.Skills.Select(s => s.Id).Where(picked.Contains)];
            picked.ExceptWith(there.Skip(Room(tier, picked) - 1));
        }

        _ = picked.Add(skill);
        if (Weapon.Requires.TryGetValue(skill, out string? needed) && managed.Contains(needed) && !picked.Contains(needed))
        {
            Pick(picked, needed);
        }
    }

    /// <summary>How many skills of <paramref name="tier"/> can be picked together: two for the one level that takes the extra pick.</summary>
    private int Room(SkillTier tier, HashSet<string> picked) =>
        picked.Contains(ExtraPick) && BelowExtraPick().Contains(tier) && !BelowExtraPick().Any(t => t != tier && t.Skills.Count(s => picked.Contains(s.Id)) > 1) ? 2 : 1;

    /// <summary>The levels the extra pick can go to: those between the starting skills and the class specialisation.</summary>
    private IEnumerable<SkillTier> BelowExtraPick()
    {
        int level = Tiers.FirstOrDefault(t => t.Skills.Any(s => s.Id == ExtraPick))?.Level ?? 0;
        return Tiers.Where(t => t.Level > 0 && t.Level < level);
    }

    private void DropExtraPicks(HashSet<string> picked)
    {
        foreach (SkillTier tier in BelowExtraPick())
        {
            picked.ExceptWith(tier.Skills.Select(s => s.Id).Where(picked.Contains).Skip(1).ToList());
        }
    }

    /// <summary>Drops what needs a skill that is no longer picked.</summary>
    private void DropOrphans(HashSet<string> picked)
    {
        while (picked.FirstOrDefault(s => Weapon.Requires.TryGetValue(s, out string? needed) && managed.Contains(needed) && !picked.Contains(needed)) is { } orphan)
        {
            _ = picked.Remove(orphan);
        }
    }

    /// <summary>The unit's other skills stay where they were; the picks follow them in the tree's order. Back to the saved picks, the saved count returns.</summary>
    private void Apply(HashSet<string> picked, string kind)
    {
        List<string> learnt =
        [
            .. savedSkills.Where(s => managed.Contains(s) ? picked.Contains(s) : unit.LearntSkills.Contains(s)),
            .. unit.LearntSkills.Where(s => !managed.Contains(s) && !savedSkills.Contains(s)), // a mutation learnt since
            .. Tiers.SelectMany(t => t.Skills).Select(s => s.Id).Where(s => picked.Contains(s) && !savedSkills.Contains(s)),
        ];
        bool unchanged = kind == savedKind && picked.SetEquals(savedSkills.Where(managed.Contains));
        unit.SetSkills(learnt, kind);
        unit.SetSkills(learnt, kind, unchanged ? savedUsedUpgrades : UsedUpgrades);
        unit.Improvements.Sync();
    }
}
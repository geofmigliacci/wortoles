using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>
/// The improved versions of a unit's skills (level 2 and above in <see cref="Unit.SkillLevels"/>). A skill the unit no longer has loses its
/// improvement, and gets it back, at the level the save had, when the unit has it again.
/// </summary>
public sealed class SkillImprovements
{
    private readonly Unit unit;
    private readonly GameCatalog data;
    private readonly HashSet<string> seen = [];
    private HashSet<string> picked = [];
    private IReadOnlyDictionary<string, int> saved = new Dictionary<string, int>();

    internal SkillImprovements(Unit unit, GameCatalog data)
    {
        this.unit = unit;
        this.data = data;
    }

    /// <summary>The learned skills and class skills that have an improved version; none for a unit without a skill tree.</summary>
    public IReadOnlyList<Skill> ForClass => unit.Skills is null ? [] : Improvable([.. unit.LearntSkills, .. data.FindClass(unit.Kind!)?.Skills.Select(s => s.Skill) ?? []]);

    /// <summary>The unlocked Cavalier skills that have an improved version.</summary>
    public IReadOnlyList<Skill> ForRider => Improvable(unit.Cavalier?.Unlocked ?? []);

    public bool IsImproved(string skill) => picked.Contains(skill);

    /// <summary>Improves a skill the unit has, or takes the improvement back.</summary>
    public void Set(string skill, bool improved)
    {
        if (ForClass.Concat(ForRider).All(d => d.Id != skill))
        {
            throw new ArgumentException($"{skill} has no improved version on this unit.", nameof(skill));
        }

        HashSet<string> wanted = [.. picked];
        _ = improved ? wanted.Add(skill) : wanted.Remove(skill);
        Write(wanted); // throws when the save cannot take it, before anything is remembered
        picked = wanted;
    }

    internal void Load(IReadOnlyDictionary<string, int> levels)
    {
        saved = levels;
        picked = [.. levels.Where(e => e.Value > 1).Select(e => e.Key)];
    }

    /// <summary>Remembers the skills the unit has, so that one it later drops loses its level.</summary>
    internal void Track() => seen.UnionWith(ForClass.Concat(ForRider).Select(d => d.Id));

    /// <summary>Brings the unit's skill levels in line with its skills; called after those change.</summary>
    internal void Sync() => Write(picked);

    private List<Skill> Improvable(IEnumerable<string> skills) => [.. skills.Distinct().Select(data.FindSkill).OfType<Skill>().Where(d => d.MaxLevel > 1)];

    private void Write(HashSet<string> improved)
    {
        Track();
        Dictionary<string, int> levels = new(saved);
        foreach (string skill in seen)
        {
            _ = levels.Remove(skill);
        }

        foreach (Skill def in ForClass.Concat(ForRider).Where(d => improved.Contains(d.Id)))
        {
            levels[def.Id] = saved.TryGetValue(def.Id, out int level) && level > 1 ? level : 2;
        }

        if (levels.Count != unit.SkillLevels.Count || levels.Any(e => !unit.SkillLevels.TryGetValue(e.Key, out int l) || l != e.Value))
        {
            unit.SetSkillLevels(levels);
        }
    }
}
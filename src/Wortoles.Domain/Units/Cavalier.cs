using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>
/// A rider's Cavalier skills, each unlocked by an objective. A skill can only be unlocked here (the objective is then completed for it,
/// as the game does); the ones the save already has stay.
/// </summary>
public sealed class Cavalier
{
    private readonly GameCatalog data;
    private readonly IReadOnlyList<string> savedUnlocked;
    private readonly IReadOnlyList<string> savedActive;
    private readonly Goal? savedObjective;
    private readonly bool canEdit;

    internal Cavalier(GameCatalog data, IReadOnlyList<string> unlocked, IReadOnlyList<string> active, string? selected, Goal? objective, bool canEdit)
    {
        this.data = data;
        this.canEdit = canEdit;
        savedUnlocked = Unlocked = unlocked;
        savedActive = Active = active;
        savedObjective = Objective = objective;
        Selected = selected;
    }

    public IReadOnlyList<string> Unlocked { get; private set; }
    public IReadOnlyList<string> Active { get; private set; }
    public string? Selected { get; }

    /// <summary>The objective in progress with the numbers to reach; null when none was started.</summary>
    public Goal? Objective { get; private set; }

    /// <summary>The rows of the game's Cavalier screen: every class skill that has an objective, each row in the order of the objectives.</summary>
    public IReadOnlyList<SkillTier> Tiers =>
    [
        .. data.Classes
            .SelectMany(c => c.Skills.Where(s => s.MinLevel is not null && c.Goals.ContainsKey(s.Skill)).Select(s => (Row: s.MinLevel!.Value, s.Skill, Goals: c.Goals[s.Skill])))
            .GroupBy(t => t.Row)
            .OrderBy(g => g.Key)
            .Select(g => new SkillTier(g.Key,
            [
                .. g.OrderBy(t => t.Goals.Count > 0 ? t.Goals[0] : string.Empty, StringComparer.Ordinal).Select(t => data.FindSkill(t.Skill)).OfType<Skill>(),
            ])),
    ];

    /// <summary>Called after the unlocked skills change.</summary>
    internal Action? Changed { get; set; }

    /// <summary>Whether the save already had the skill unlocked.</summary>
    public bool WasUnlocked(string skill) => savedUnlocked.Contains(skill);

    /// <summary>What the game asks for before it unlocks the skill; null when the game data does not say.</summary>
    public string? ObjectiveOf(string skill) => GoalsOf(skill) is [string goal, ..] ? data.FindGoal(goal)?.Description : null;

    public void Unlock(string skill)
    {
        if (!Unlocked.Contains(skill))
        {
            SetUnlocked([.. Unlocked.Select(Describe), Describe(skill)]);
        }
    }

    /// <summary>Takes back an unlock made since the save was read.</summary>
    public void Lock(string skill)
    {
        if (WasUnlocked(skill))
        {
            throw new InvalidOperationException("An unlocked skill stays unlocked.");
        }

        SetUnlocked([.. Unlocked.Where(s => s != skill).Select(Describe)]);
    }

    /// <summary>
    /// Sets the unlocked skills. A skill newly unlocked while its objective is the rider's current one completes it the way the game does:
    /// the objective becomes the skill's upgrade objective.
    /// </summary>
    internal void SetUnlocked(IReadOnlyList<CavalierSkill> skills)
    {
        if (skills.Any(s => string.IsNullOrWhiteSpace(s.Skill)) || skills.Select(s => s.Skill).Distinct().Count() != skills.Count || skills.Count > 64)
        {
            throw new ArgumentException("Skills must be distinct, non-empty ids (at most 64).", nameof(skills));
        }

        if (!canEdit)
        {
            throw new NotSupportedException("This save does not store the rider's skills.");
        }

        List<string> ids = [.. skills.Select(s => s.Skill)];
        List<string> newly = [.. ids.Except(savedUnlocked)];
        Goal? objective = savedObjective;
        if (savedObjective is not null
            && skills.FirstOrDefault(s => newly.Contains(s.Skill) && s.Goal == savedObjective.Id && s.Upgrade is not null)?.Upgrade is { } upgrade)
        {
            if (!SameShape(savedObjective.Conds, upgrade.Conds))
            {
                throw new NotSupportedException($"The objective {upgrade.Id} does not have the shape of the saved one.");
            }

            objective = upgrade;
        }

        Unlocked = ids;
        Active = [.. savedActive.Where(ids.Contains), .. newly.Where(s => !savedActive.Contains(s))];
        Objective = objective;
        Changed?.Invoke();
    }

    private static bool SameShape(IReadOnlyList<GoalCond> saved, IReadOnlyList<GoalCond> wanted) =>
        saved.Count == wanted.Count && saved.Zip(wanted).All(p => p.First.Kind == p.Second.Kind && SameShape(p.First.Sub, p.Second.Sub));

    /// <summary>A skill with the objectives the game ties to it.</summary>
    private CavalierSkill Describe(string skill)
    {
        IReadOnlyList<string> goals = GoalsOf(skill);
        return new CavalierSkill(skill, goals.Count > 0 ? goals[0] : null, goals.Count > 1 ? data.FindGoal(goals[1]) : null);
    }

    private IReadOnlyList<string> GoalsOf(string skill) => data.Classes.Select(c => c.Goals.GetValueOrDefault(skill)).FirstOrDefault(g => g is not null) ?? [];
}
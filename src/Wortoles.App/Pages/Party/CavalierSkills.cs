using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The Cavalier tab: a rider's <see cref="Cavalier"/> skills as the game's specialization screen lays them out: rows of skills, each unlocked by an objective.</summary>
public sealed class CavalierSkills
{
    private readonly Cavalier rider;
    private readonly Func<Action, bool> attempt;

    private CavalierSkills(Unit unit, Cavalier rider, IReadOnlyList<SkillTier> tiers, IItemIconProvider? icons, Func<Action, bool> attempt)
    {
        this.rider = rider;
        this.attempt = attempt;
        Groups = [.. tiers.Select(t => new SkillGroup(t.Level, [.. t.Skills.Select(Tile)], $"Row {t.Level}"))];
        Improvements = new Improvements(unit.Improvements, () => unit.Improvements.ForRider, icons, attempt);
        Show();

        SkillTile Tile(Skill def) => new(def, Toggle) { Icon = icons?.GetIcon(def.Icon), Objective = rider.ObjectiveOf(def.Id) };
    }

    public IReadOnlyList<SkillGroup> Groups { get; }

    /// <summary>The improved versions of the unlocked skills. Written as the skill's level in the unit's <c>skillLevels</c>; the objective is left as it is.</summary>
    public Improvements Improvements { get; }

    /// <summary>Null when the unit is not a rider or the game data has no Cavalier skills.</summary>
    public static CavalierSkills? Create(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt)
    {
        if (unit.Cavalier is not { } rider)
        {
            return null;
        }

        IReadOnlyList<SkillTier> tiers = rider.Tiers;
        return tiers.Count == 0 ? null : new CavalierSkills(unit, rider, tiers, icons, attempt);
    }

    private void Toggle(SkillTile tile)
    {
        string skill = tile.Skill.Id;
        if (rider.WasUnlocked(skill))
        {
            return;
        }

        _ = attempt(() =>
        {
            if (rider.Unlocked.Contains(skill))
            {
                rider.Lock(skill);
            }
            else
            {
                rider.Unlock(skill);
            }
        });
        Show();
    }

    private void Show()
    {
        foreach (SkillTile t in Groups.SelectMany(g => g.Tiles))
        {
            t.IsSelected = rider.Unlocked.Contains(t.Skill.Id);
        }

        Improvements.Refresh();
    }
}
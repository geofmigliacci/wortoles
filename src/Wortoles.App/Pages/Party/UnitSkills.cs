using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>
/// The tiles of a unit's <see cref="SkillTree"/>, as in the game's specialization screen. A pick above the unit's level is shown locked
/// but can still be kept or removed.
/// </summary>
public sealed class UnitSkills : ObservableObject
{
    private readonly Unit unit;
    private readonly SkillTree tree;
    private readonly Func<Action, bool> attempt;
    private readonly Action specialized;

    public UnitSkills(Unit unit, SkillTree tree, IItemIconProvider? icons, Func<Action, bool> attempt, Action specialized)
    {
        this.unit = unit;
        this.tree = tree;
        this.attempt = attempt;
        this.specialized = specialized;
        Groups = [.. tree.Tiers.Select(t => new SkillGroup(t.Level, [.. t.Skills.Select(d => new SkillTile(d, Toggle))]))];
        Specs = [.. tree.Specializations.OrderBy(c => c.IsAdvanced).Select(c => new SpecTile(c, tree.FirstSkill(c)))];
        Improvements = new Improvements(unit.Improvements, () => unit.Improvements.ForClass, icons, attempt);
        if (icons is not null)
        {
            foreach (SkillTile t in Groups.SelectMany(g => g.Tiles))
            {
                t.Icon = icons.GetIcon("skill:" + t.Skill.Id, t.Skill.Icon);
            }

            foreach (SpecTile s in Specs)
            {
                s.Icon = icons.GetIcon("skill:" + s.Skill?.Id, s.Skill?.Icon);
            }
        }

        Show();
    }

    public string ClassName => tree.Weapon.Name;
    public bool HasExtraPick => tree.HasExtraPick;
    public IReadOnlyList<SkillGroup> Groups { get; }

    /// <summary>The improved versions of the skills the unit has (its learned skills and the skills of its class).</summary>
    public Improvements Improvements { get; }

    /// <summary>The specializations, those of the first choice before the advanced ones.</summary>
    public IReadOnlyList<SpecTile> Specs { get; }

    public bool HasSpecs => Specs.Count > 0;

    /// <summary>The specialization the unit has; setting another one changes its class.</summary>
    public SpecTile? CurrentSpec
    {
        get => Specs.FirstOrDefault(s => s.IsCurrent);
        set
        {
            // A drop-down that is switching units writes null, or a row of the unit it showed before.
            if (value is null || value.IsCurrent || !Specs.Contains(value))
            {
                return;
            }

            Edit(() => tree.Specialize(value.Class.Id));
            OnPropertyChanged();
            specialized();
        }
    }

    /// <summary>Greys out the levels above the unit's level as the game shows it (the stored level plus one).</summary>
    public void SetUnitLevel(int level)
    {
        foreach (SkillGroup g in Groups)
        {
            g.IsLocked = g.Level > level;
            foreach (SkillTile t in g.Tiles)
            {
                t.IsLocked = g.IsLocked;
            }
        }
    }

    private void Toggle(SkillTile tile) => Edit(() => tree.Toggle(tile.Skill.Id));

    private void Edit(Action edit)
    {
        _ = attempt(edit);
        Show();
    }

    /// <summary>Makes the tiles say what the unit holds.</summary>
    private void Show()
    {
        foreach (SkillTile t in Groups.SelectMany(g => g.Tiles))
        {
            t.IsSelected = tree.IsPicked(t.Skill.Id);
        }

        foreach (SpecTile s in Specs)
        {
            s.IsCurrent = s.Class.Id == unit.Kind;
        }

        Improvements.Refresh();
        OnPropertyChanged(nameof(HasExtraPick));
    }
}
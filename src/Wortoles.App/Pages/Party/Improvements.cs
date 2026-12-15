using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>A tile per skill of <c>skills</c>, lit when the unit has its improved version; <see cref="Refresh"/> is called whenever the unit's skills change.</summary>
public sealed partial class Improvements(SkillImprovements model, Func<IReadOnlyList<Skill>> skills, IItemIconProvider? icons, Func<Action, bool> attempt) : ObservableObject
{
    [ObservableProperty] private IReadOnlyList<SkillGroup> groups = [];

    public void Refresh()
    {
        List<SkillTile> tiles = [.. skills().Select(d => new SkillTile(d, Toggle) { IsSelected = model.IsImproved(d.Id), Icon = icons?.GetIcon("skill:" + d.Id, d.Icon) })];
        Groups = tiles.Count == 0 ? [] : [new SkillGroup(0, tiles, "Improved")];
    }

    private void Toggle(SkillTile tile)
    {
        _ = attempt(() => model.Set(tile.Skill.Id, !tile.IsSelected));
        tile.IsSelected = model.IsImproved(tile.Skill.Id);
    }
}
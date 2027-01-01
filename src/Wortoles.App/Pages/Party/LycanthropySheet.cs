using System.Collections.ObjectModel;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The Lycanthropy tab of a fighter: what it turns into, its injection and its mutations.</summary>
public sealed class LycanthropySheet : ObservableObject
{
    private readonly Unit unit;
    private readonly IItemIconProvider? icons;
    private readonly Func<Action, bool> attempt;
    private readonly Action changed;

    private LycanthropySheet(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt, Action changed)
    {
        this.unit = unit;
        this.icons = icons;
        this.attempt = attempt;
        this.changed = changed;
        Forms =
        [
            new(null, "Not infected", "Stays human, without injection or mutations.", null, ChooseForm),
            .. unit.Lycanthropy.Forms.Select(f => new LycanthropyTile(f.Id, FormName(f.Id), f.Name, icons?.GetIcon(f.Icon), ChooseForm)),
        ];
        Injections = [.. unit.Lycanthropy.Injections.Select(i => Tile(i, ChooseInjection))];
        Refresh();
    }

    public IReadOnlyList<LycanthropyTile> Forms { get; }
    public IReadOnlyList<LycanthropyTile> Injections { get; }

    /// <summary>The mutations for the unit's form.</summary>
    public ObservableCollection<LycanthropyTile> Mutations { get; } = [];

    public bool IsInfected => unit.Lycanthropy.Form is not null;

    /// <summary>What to say of the fighter in a word or two; null for one that is not infected.</summary>
    public string? Summary => IsInfected ? $"Lycanthrope ({FormName(unit.Lycanthropy.Form!).ToLowerInvariant()})" : null;

    /// <summary>The head of the wolf or the bear; null for a fighter that is not infected.</summary>
    public IImage? Portrait => Forms.FirstOrDefault(f => f.IsSelected)?.Icon;

    /// <summary>Null for a unit that cannot be a lycanthrope.</summary>
    public static LycanthropySheet? Create(Unit unit, IItemIconProvider? icons, Func<Action, bool> attempt, Action changed) =>
        unit.Lycanthropy.Forms.Count == 0 ? null : new LycanthropySheet(unit, icons, attempt, changed);

    /// <summary>Makes the tiles say what the unit holds.</summary>
    public void Refresh()
    {
        Mutations.Update([.. unit.Lycanthropy.Mutations.Select(m => Mutations.FirstOrDefault(t => t.Id == m.SkillId) ?? Tile(m, ChooseMutation))]);
        foreach (LycanthropyTile tile in Forms)
        {
            tile.IsSelected = tile.Id == unit.Lycanthropy.Form;
        }

        foreach (LycanthropyTile tile in Injections)
        {
            tile.IsSelected = tile.Id == unit.Lycanthropy.Injection;
        }

        foreach (LycanthropyTile tile in Mutations)
        {
            tile.IsSelected = unit.LearntSkills.Contains(tile.Id);
        }

        OnPropertyChanged(nameof(IsInfected));
        OnPropertyChanged(nameof(Portrait));
        OnPropertyChanged(nameof(Summary));
    }

    private static string FormName(string form) => form == "WerewolfBear" ? "Bear" : "Wolf";

    /// <summary>The picture is the syringe or the mutation; the name and the text are those of the skill.</summary>
    private LycanthropyTile Tile(Item item, Action<LycanthropyTile> choose) =>
        new(item.SkillId, item.Skill!.Name, GameText.PlainText(item.Skill.Description), icons?.GetIcon(item), choose);

    private void ChooseForm(LycanthropyTile tile) => Edit(() => unit.Lycanthropy.SetForm(tile.Id));

    private void ChooseInjection(LycanthropyTile tile) => Edit(() => unit.Lycanthropy.SetInjection(tile.IsSelected ? null : tile.Id));

    private void ChooseMutation(LycanthropyTile tile) => Edit(() => unit.Lycanthropy.SetMutation(tile.Id!, !tile.IsSelected));

    private void Edit(Action edit)
    {
        _ = attempt(edit);
        Refresh();
        changed();
    }
}
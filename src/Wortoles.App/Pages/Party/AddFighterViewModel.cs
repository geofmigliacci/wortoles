using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>State of the "Add fighter" dialog: a searchable list of classes and animals, plus the newcomer's name and sex.</summary>
public sealed partial class AddFighterViewModel : PickerViewModel<FighterChoice>
{
    private readonly List<FighterChoice> all;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NameProblem))] private string name = string.Empty;

    /// <summary>0 for male, 1 for female, as the drop-down lists them.</summary>
    [ObservableProperty] private int sex;

    public AddFighterViewModel(GameCatalog catalog, IItemIconProvider icons) =>
        all = [.. catalog.Recruits
            .Select(c => new FighterChoice(c, catalog, c.IsSpecialization && c.WeaponType is not null ? icons.GetIcon(catalog.FindSkill(c.Skills[0].Skill)?.Icon) : null))
            .OrderBy(c => c.Class.IsWeaponClass ? 0 : c.Class.WeaponType is not null ? 1 : 2)
            .ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)];

    /// <summary>The classes whose name or group contains the search text.</summary>
    public override IEnumerable<FighterChoice> Results => string.IsNullOrWhiteSpace(Search)
        ? all
        : [.. all.Where(c => $"{c.Name} {c.Group}".Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    public override string? Description => Selected?.Description;

    public int MaxNameLength { get; } = UnitRules.MaxRenameLength;

    public override bool CanAdd => base.CanAdd && NameProblem is null;

    /// <summary>Why the game would not take the name typed; null when it would, or when none is typed.</summary>
    public string? NameProblem => string.IsNullOrWhiteSpace(Name) ? null : UnitRules.NameProblem(Name);

    /// <summary>The class's name, which a newcomer gets when none is typed.</summary>
    public string DefaultName => Selected?.Name ?? string.Empty;

    protected override void OnSearchChanged() => OnPropertyChanged(nameof(Results));

    protected override void OnSelectedChanged() => OnPropertyChanged(nameof(DefaultName));
}
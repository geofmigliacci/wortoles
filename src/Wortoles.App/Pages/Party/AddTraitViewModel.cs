using Wortoles.App.Common;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Party;

/// <summary>State of the "Add trait" dialog (and of the profession one): a searchable list of the traits the game knows.</summary>
public sealed class AddTraitViewModel(IReadOnlyList<Trait> choices) : PickerViewModel<Trait>
{
    public string Title { get; init; } = "Add trait";

    /// <summary>The traits whose name contains the search text, in the order given.</summary>
    public override IEnumerable<Trait> Results => string.IsNullOrWhiteSpace(Search)
        ? choices
        : [.. choices.Where(t => t.Name.Contains(Search.Trim(), StringComparison.CurrentCultureIgnoreCase))];

    /// <summary>What the selected trait does at level 1, the level a new trait starts at.</summary>
    public override string? Description => Selected is { } t ? t.DescriptionAt(1) : null;

    protected override void OnSearchChanged() => OnPropertyChanged(nameof(Results));
}
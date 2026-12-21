using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>
/// State of the "Add item" dialog: a searchable list of items the game allows in the chest, plus count and gear fields. The oil and reinforcement
/// dialogs have no fields, and say what each entry does.
/// </summary>
public partial class AddItemViewModel : PickerViewModel<AddCandidate>
{
    private const int MaxResults = 120;

    private readonly List<AddCandidate> all;
    private readonly IItemIconProvider icons;

    private readonly ObservableCollection<AddCandidate> results = [];
    [ObservableProperty] private int count = 1;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Details))] private int quality;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Details))] private int level = 1;

    /// <param name="effects">Given for oils and reinforcements: what they do then replaces their type under the name and their id in the search.</param>
    public AddItemViewModel(IEnumerable<Item> items, IItemIconProvider icons, IItemEffectText? effects = null)
    {
        this.icons = icons;
        IsAttachment = effects is not null;
        all = items.Where(d => d.CanBeAdded)
            .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => effects is null ? new AddCandidate(d, ItemDetails.TypeLine(d, d.IsGear), d.Kind, d.Kind) : Attachment(d, effects.Describe(d)))
            .ToList();
        Refilter();
    }

    public override IEnumerable<AddCandidate> Results => results;

    public bool IsGear => Selected?.Item.IsGear ?? false;

    /// <summary>An oil or a reinforcement: it has no count, stars or level to choose.</summary>
    public bool IsAttachment { get; }

    /// <summary>The card of the selected item with the stars and level it will be added with.</summary>
    public ItemDetails? Details => Selected is { Item: { } item } ? new(item.Name, item, item.IsGear, item.IsGear ? Quality : 0, Level, icons) : null;

    protected override string SearchHint => IsAttachment ? "Try another name, or an effect like \"dexterity\"." : base.SearchHint;

    protected override void OnSearchChanged() => Refilter();

    protected override void OnSelectedChanged()
    {
        OnPropertyChanged(nameof(IsGear));
        OnPropertyChanged(nameof(Details));
    }

    private static AddCandidate Attachment(Item item, string? effect) => new(item, effect, effect, null);

    private void Refilter()
    {
        results.Clear();
        IEnumerable<AddCandidate> hits = string.IsNullOrWhiteSpace(Search)
            ? all
            : all.Where(c => c.Matches(Search));
        List<AddCandidate> shown = hits.Take(MaxResults).ToList();
        foreach (AddCandidate c in shown)
        {
            c.Icon ??= icons.GetIcon(c.Item);
            c.RarityBackground ??= icons.GetRarityBackground(c.Item.Rarity);
            results.Add(c);
        }
    }
}
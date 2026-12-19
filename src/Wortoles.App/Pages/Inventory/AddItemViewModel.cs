using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>
/// State of the "Add item" dialog: a searchable list of items the game allows in the chest, plus count and gear fields. The oil and reinforcement
/// dialogs use the list alone.
/// </summary>
public partial class AddItemViewModel : PickerViewModel<AddCandidate>
{
    private const int MaxResults = 120;

    private readonly List<AddCandidate> all;
    private readonly IItemIconProvider icons;

    private readonly ObservableCollection<AddCandidate> results = [];
    [ObservableProperty] private int count = 1;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Stats))] private int quality;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(Stats))] private int level = 1;

    public AddItemViewModel(IEnumerable<Item> items, IItemIconProvider icons)
    {
        this.icons = icons;
        all = items.Where(d => d.CanBeAdded)
            .OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(d => new AddCandidate(d))
            .ToList();
        Refilter();
    }

    public override IEnumerable<AddCandidate> Results => results;

    public bool IsGear => Selected?.Item.IsGear ?? false;

    public override string? Description => Selected?.Item.Description;

    public override IReadOnlyList<string> Stats =>
        [.. (Selected is not { Item: { } item } ? [] : item.IsGear ? GearRules.Stats(item, Quality, Level) : item.Stats ?? []).Select(ItemStatText.Format)];

    protected override void OnSearchChanged() => Refilter();

    protected override void OnSelectedChanged() => OnPropertyChanged(nameof(IsGear));

    private void Refilter()
    {
        results.Clear();
        IEnumerable<AddCandidate> hits = string.IsNullOrWhiteSpace(Search)
            ? all
            : all.Where(c => c.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)
                || c.Kind.Contains(Search, StringComparison.OrdinalIgnoreCase));
        List<AddCandidate> shown = hits.Take(MaxResults).ToList();
        foreach (AddCandidate c in shown)
        {
            c.Icon ??= icons.GetIcon(c.Item);
            results.Add(c);
        }
    }
}
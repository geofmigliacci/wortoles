using System.Collections.ObjectModel;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The Party tab: the fighters of the save and their character sheets.</summary>
public partial class PartyViewModel(IItemIconProvider icons, IDialogService dialogs) : ObservableObject, ISaveSection, IPage
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSelection))] private UnitRow? selectedUnit;

    public event Action? EditsChanged;

    /// <summary>Raised with the reason when the save cannot take an edit.</summary>
    public event Action<string>? Failed;

    public string Title => "Party";

    public ObservableCollection<UnitRow> Units { get; } = [];

    public bool HasSelection => SelectedUnit is not null;
    public int UnitCount => Units.Count;

    /// <summary>The fighters the list shows; <see cref="UnitCount"/> also counts every other unit in the save.</summary>
    public int FighterCount => Units.Count(u => u.InParty);

    public IEnumerable<UnitRow> VisibleUnits => Units.Where(u => u.InParty);

    public Task LoadAsync(Campaign? campaign, GameCatalog? catalog)
    {
        SelectedUnit = null;
        Units.Clear();
        if (campaign is not null && catalog is not null)
        {
            IImage? gold = catalog.Find("Gold") is { } coin ? icons.GetIcon(coin) : null;
            foreach (Unit unit in campaign.Units)
            {
                UnitRow row = new(unit, catalog.Traits, icons, dialogs, message => Failed?.Invoke(message)) { GoldIcon = gold };
                row.Edited += () => EditsChanged?.Invoke();
                Units.Add(row);
            }
        }

        OnPropertyChanged(nameof(VisibleUnits));
        OnPropertyChanged(nameof(UnitCount));
        OnPropertyChanged(nameof(FighterCount));
        SelectedUnit = VisibleUnits.FirstOrDefault();
        EditsChanged?.Invoke();
        return Task.CompletedTask;
    }

    public object? CaptureView() => SelectedUnit?.Unit.Uid;

    public void RestoreView(object? state)
    {
        if (state is int uid)
        {
            SelectedUnit = Units.FirstOrDefault(u => u.Unit.Uid == uid);
        }
    }
}
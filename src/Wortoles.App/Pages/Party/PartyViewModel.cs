using System.Collections.ObjectModel;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The Party tab: the fighters of the save and their character sheets.</summary>
public partial class PartyViewModel(IItemIconProvider icons, IDialogService dialogs) : ObservableObject, ISaveSection, IPage
{
    private Campaign? campaign;
    private GameCatalog? catalog;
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
        this.campaign = campaign;
        this.catalog = catalog;
        if (campaign is not null && catalog is not null)
        {
            IImage? gold = GoldIcon(catalog);
            foreach (Unit unit in campaign.Units)
            {
                Units.Add(Row(unit, catalog, gold));
            }
        }

        UnitsChanged();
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

    [RelayCommand]
    private async Task AddFighterAsync()
    {
        if (campaign is not { } party || catalog is not { } game)
        {
            return;
        }

        if (party.WhyNotChangeParty is { } why)
        {
            Failed?.Invoke(why);
            return;
        }

        AddFighterViewModel dialog = new(game, icons);
        if (!await dialogs.PickFighterAsync(dialog) || dialog.Selected is not { } choice || party != campaign) // another save was opened meanwhile
        {
            return;
        }

        Unit unit = party.AddFighter(choice.Class, string.IsNullOrWhiteSpace(dialog.Name) ? dialog.DefaultName : dialog.Name, dialog.Sex == 1);
        UnitRow row = Row(unit, game, GoldIcon(game));
        Units.Add(row);
        UnitsChanged();
        SelectedUnit = row;
        EditsChanged?.Invoke();
    }

    [RelayCommand]
    private async Task RemoveFighterAsync()
    {
        if (campaign is not { } party || SelectedUnit is not { } row)
        {
            return;
        }

        if (party.WhyNotRemove(row.Unit) is { } why)
        {
            Failed?.Invoke(why);
            return;
        }

        if (!await dialogs.ConfirmRemoveFighterAsync(row.Display) || party != campaign) // another save was opened meanwhile
        {
            return;
        }

        int place = VisibleUnits.ToList().IndexOf(row);
        party.RemoveFighter(row.Unit);
        Units.Remove(row);
        UnitsChanged();
        SelectedUnit = VisibleUnits.ElementAtOrDefault(place) ?? VisibleUnits.LastOrDefault();
        EditsChanged?.Invoke();
    }

    private IImage? GoldIcon(GameCatalog game) => game.Find("Gold") is { } coin ? icons.GetIcon(coin) : null;

    private UnitRow Row(Unit unit, GameCatalog game, IImage? gold)
    {
        UnitRow row = new(unit, game.Traits, icons, dialogs, message => Failed?.Invoke(message)) { GoldIcon = gold };
        row.Edited += () => EditsChanged?.Invoke();
        return row;
    }

    private void UnitsChanged()
    {
        OnPropertyChanged(nameof(VisibleUnits));
        OnPropertyChanged(nameof(UnitCount));
        OnPropertyChanged(nameof(FighterCount));
    }
}
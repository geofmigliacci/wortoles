using System.Collections.ObjectModel;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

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
    public FASymbol Icon => FASymbol.People;

    public ObservableCollection<UnitRow> Units { get; } = [];

    public bool HasSelection => SelectedUnit is not null;
    public int UnitCount => Units.Count;

    /// <summary>The fighters the list shows; <see cref="UnitCount"/> also counts every other unit in the save.</summary>
    public int FighterCount => Units.Count(u => u.InParty);

    public IEnumerable<UnitRow> VisibleUnits => Units.Where(u => u.InParty);

    public SheetTab FighterTab { get; } = new("Fighter") { IsSelected = true };
    public SheetTab SkillsTab { get; } = new("Skills");
    public SheetTab CavalierTab { get; } = new("Cavalier");
    public SheetTab LycanthropyTab { get; } = new("Lycanthropy");
    public SheetTab AppearanceTab { get; } = new("Appearance");
    public IReadOnlyList<SheetTab> Tabs => [FighterTab, AppearanceTab, SkillsTab, CavalierTab, LycanthropyTab];

    /// <summary>The tab shown; it stays from one fighter to the next when the other has it too.</summary>
    public SheetTab? SelectedTab
    {
        get => Tabs.First(t => t.IsSelected);
        set
        {
            if (value is { IsShown: true })
            {
                foreach (SheetTab tab in Tabs)
                {
                    tab.IsSelected = tab == value;
                }
            }

            OnPropertyChanged();
        }
    }

    public Task LoadAsync(Campaign? campaign, GameCatalog? catalog)
    {
        SelectedUnit = null;
        Dictionary<UnitLook, IImage> heads = [];
        foreach (UnitRow row in Units)
        {
            if (row.Head is { Look: { } look, Picture: { } picture })
            {
                heads[look] = picture;
            }
        }

        Units.Clear();
        this.campaign = campaign;
        this.catalog = catalog;
        if (campaign is not null && catalog is not null)
        {
            IImage? gold = GoldIcon(catalog);
            foreach (Unit unit in campaign.Units)
            {
                UnitRow row = Row(unit, catalog, gold);
                row.Head?.Take(heads);
                Units.Add(row);
            }
        }

        UnitsChanged();
        _ = DrawHeadsAsync([.. VisibleUnits]);
        EditsChanged?.Invoke();
        return Task.CompletedTask;
    }

    public object? CaptureView() => (SelectedUnit?.Unit.Uid, SelectedTab);

    /// <summary>Selects once, straight after a load: a fighter or a tab shown on the way would be seen for a moment.</summary>
    public void RestoreView(object? state)
    {
        (int? uid, SheetTab tab) = state is (int u, SheetTab t) ? ((int?)u, t) : (null, FighterTab);
        SelectedUnit = Units.FirstOrDefault(r => r.Unit.Uid == uid) ?? VisibleUnits.FirstOrDefault();
        SelectedTab = tab;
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

        Unit unit = party.AddFighter(choice.Class, string.IsNullOrWhiteSpace(dialog.Name) ? null : dialog.Name, dialog.Sex == 1);
        UnitRow row = Row(unit, game, GoldIcon(game));
        Units.Add(row);
        UnitsChanged();
        SelectedUnit = row;
        _ = row.Head?.DrawAsync();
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

    partial void OnSelectedUnitChanged(UnitRow? value)
    {
        if (value is null)
        {
            return; // no sheet is shown; the tabs wait for the next fighter
        }

        SkillsTab.IsShown = value.HasSkills;
        CavalierTab.IsShown = value.HasCavalier;
        LycanthropyTab.IsShown = value.Lycanthropy is not null;
        AppearanceTab.IsShown = value.Appearance is not null;
        if (SelectedTab is { IsShown: false })
        {
            SelectedTab = FighterTab;
        }
    }

    /// <summary>One after the other: they share the graphics card, and each would hold a thread while it waits.</summary>
    private async Task DrawHeadsAsync(IReadOnlyList<UnitRow> rows)
    {
        foreach (UnitRow row in rows.TakeWhile(r => Units.Contains(r))) // until another save is opened
        {
            if (row.Head is { } head)
            {
                await head.DrawAsync();
            }
        }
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
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Players;

namespace Wortoles.App.Pages.Compendium;

/// <summary>The Compendium page: every recipe and knowledge by tool tab, with its state per player.</summary>
public partial class CompendiumViewModel(IItemIconProvider icons) : PlayerScopedViewModel<PlayerCompendiumView>, ISaveSection, IPage
{
    [ObservableProperty] private CompendiumTab? selectedTab;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoData))] private bool hasCompendium;
    [ObservableProperty] private string search = string.Empty;
    [ObservableProperty] private bool hideUnknown;
    [ObservableProperty] private bool hideLearned;

    public event Action? EditsChanged;

    public string Title => "Compendium";
    public FASymbol Icon => FASymbol.Library;

    /// <summary>Why the search and the two "hide" switches leave nothing of the tab; null when something is shown.</summary>
    public EmptyNotice? Notice => SelectedTab is not { Total: > 0, Items.Count: 0 } ? null : new(
        FASymbol.Find,
        Search.Trim() is { Length: > 0 } text ? $"No result for \"{text}\"" : NothingLeft(),
        IsFiltered ? HiddenText() : "No recipe of this tab has this name.",
        IsFiltered ? "Show all" : "Clear search",
        ShowAllCommand);

    /// <summary>Says that the save has nothing for this page; null when it does.</summary>
    public EmptyNotice? NoData => HasCompendium ? null : new(Icon, "No Compendium data", "This save has nothing to edit here.");

    /// <summary>Whether an edit can make a recipe appear or disappear.</summary>
    private bool IsFiltered => HideUnknown || HideLearned;

    public Task LoadAsync(Campaign? campaign, GameCatalog? catalog)
    {
        Players.Clear();
        SelectedPlayer = null;
        if (campaign is not null && catalog is not null)
        {
            foreach (Player player in campaign.Players.Where(p => p.Compendium is not null))
            {
                Players.Add(new PlayerCompendiumView(player, catalog, icons, Changed));
            }
        }

        HasCompendium = Players.Count > 0;
        PlayersChanged();
        SelectedPlayer = Players.FirstOrDefault();
        EditsChanged?.Invoke();
        return Task.CompletedTask;
    }

    public object? CaptureView() => SelectedPlayer is { } p ? (p.PlayerUid, SelectedTab?.Tool.Id) : null;

    public void RestoreView(object? state)
    {
        if (state is not ValueTuple<int, string?> key || Players.FirstOrDefault(p => p.PlayerUid == key.Item1) is not { } player)
        {
            return;
        }

        SelectedPlayer = player;
        SelectedTab = player.Tabs.FirstOrDefault(t => t.Tool.Id == key.Item2) ?? SelectedTab;
    }

    /// <summary>Re-reads the model: knowledge is shared with the Ways page, so an edit there shows here.</summary>
    public void Refresh()
    {
        foreach (PlayerCompendiumView player in Players)
        {
            player.Refresh();
        }

        if (IsFiltered)
        {
            Filter();
        }
    }

    protected override void OnPlayerSelected(PlayerCompendiumView? value) => SelectedTab = value is { Tabs.Count: > 0 } ? value.Tabs[0] : null;

    partial void OnSelectedTabChanged(CompendiumTab? value) => Filter();

    partial void OnSearchChanged(string value) => Filter();

    partial void OnHideUnknownChanged(bool value) => Filter();

    partial void OnHideLearnedChanged(bool value) => Filter();

    private string NothingLeft()
    {
        if (!HideLearned)
        {
            return "Nothing known in this tab";
        }

        return HideUnknown ? "Nothing to learn among what is known" : "Everything in this tab is learned";
    }

    private string HiddenText()
    {
        if (HideUnknown && HideLearned)
        {
            return "Unknown and learned recipes are hidden.";
        }

        return HideLearned ? "Learned recipes are hidden." : "Unknown recipes are hidden.";
    }

    private void Filter()
    {
        SelectedTab?.Filter(Search, HideUnknown, HideLearned);
        OnPropertyChanged(nameof(Notice));
    }

    private void Changed()
    {
        if (IsFiltered)
        {
            Filter();
        }

        EditsChanged?.Invoke();
    }

    [RelayCommand]
    private void ShowAll()
    {
        Search = string.Empty;
        HideUnknown = false;
        HideLearned = false;
    }

    /// <summary>Opens every tab in the game for the selected player.</summary>
    [RelayCommand]
    private void DiscoverAll()
    {
        foreach (CompendiumTab tab in SelectedPlayer?.Tabs ?? [])
        {
            tab.IsDiscovered = true;
        }
    }
}
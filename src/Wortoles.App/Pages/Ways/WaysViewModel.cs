using CommunityToolkit.Mvvm.ComponentModel;

using FluentAvalonia.UI.Controls;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Players;

namespace Wortoles.App.Pages.Ways;

/// <summary>The Ways tab: levels, challenge progress and knowledge of each player, with the game's rules (points, prerequisites).</summary>
public partial class WaysViewModel(IItemIconProvider icons) : PlayerScopedViewModel<PlayerWaysView>, ISaveSection, IPage
{
    [ObservableProperty] private WayRow? selectedWay;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(NoData))] private bool hasWays;

    public event Action? EditsChanged;

    public string Title => "Ways";
    public FASymbol Icon => FASymbol.Map;

    /// <summary>Says that the save has nothing for this page; null when it does.</summary>
    public EmptyNotice? NoData => HasWays ? null : new(Icon, "No Ways data", "This save has nothing to edit here.");

    public Task LoadAsync(Campaign? campaign, GameCatalog? catalog)
    {
        Players.Clear();
        SelectedPlayer = null;
        foreach (Player player in campaign?.Players.Where(p => p.Ways.Count > 0) ?? [])
        {
            PlayerWaysView view = new(player, () => EditsChanged?.Invoke());
            view.Selected = w => SelectedWay = w;
            Players.Add(view);
            foreach (WayRow w in view.Ways)
            {
                w.ApplyIcons(icons);
            }
        }

        HasWays = Players.Count > 0;
        PlayersChanged();
        SelectedPlayer = Players.FirstOrDefault();
        EditsChanged?.Invoke();
        return Task.CompletedTask;
    }

    /// <summary>Re-reads the model: knowledge is shared with the Compendium page, so an edit there shows here.</summary>
    public void Refresh()
    {
        foreach (WayRow way in Players.SelectMany(p => p.Ways))
        {
            way.Refresh();
        }
    }

    public object? CaptureView() => SelectedPlayer is { } p ? (p.PlayerUid, SelectedWay?.Way.Id) : null;

    public void RestoreView(object? state)
    {
        if (state is not ValueTuple<int, string?> key || Players.FirstOrDefault(p => p.PlayerUid == key.Item1) is not { } player)
        {
            return;
        }

        SelectedPlayer = player;
        SelectedWay = player.Ways.FirstOrDefault(w => w.Way.Id == key.Item2) ?? SelectedWay;
    }

    protected override void OnPlayerSelected(PlayerWaysView? value) => SelectedWay = value?.Ways.FirstOrDefault();

    partial void OnSelectedWayChanged(WayRow? oldValue, WayRow? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }
    }
}
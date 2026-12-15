using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.Domain.Players;

namespace Wortoles.App.Common;

/// <summary>A page that shows one player of the save at a time (more than one in a coop save).</summary>
public abstract class PlayerScopedViewModel<T> : ObservableObject where T : class, IPlayerScoped
{
    private T? selectedPlayer;

    public ObservableCollection<T> Players { get; } = [];

    public T? SelectedPlayer
    {
        get => selectedPlayer;
        set
        {
            if (SetProperty(ref selectedPlayer, value))
            {
                OnPlayerSelected(value);
            }
        }
    }

    /// <summary>The switcher is only worth showing when there is a choice.</summary>
    public bool HasPlayers => Players.Count > 1;

    protected void PlayersChanged() => OnPropertyChanged(nameof(HasPlayers));

    protected virtual void OnPlayerSelected(T? player)
    {
    }
}
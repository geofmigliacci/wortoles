using Wortoles.Domain.Players;

namespace Wortoles.App.Pages.Ways;

/// <summary>One player's Ways. The learned list is shared by the four Ways.</summary>
public sealed class PlayerWaysView : IPlayerScoped
{
    private readonly Player player;
    private readonly Action edited;

    public PlayerWaysView(Player player, Action edited)
    {
        this.player = player;
        this.edited = edited;
        Ways = [.. player.Ways.Select(w => new WayRow(w, this))];
    }

    public int PlayerUid => player.PlayerUid;
    public string Name => player.Name;
    public List<WayRow> Ways { get; }

    public Action<WayRow>? Selected { get; set; }

    /// <summary>Called after any edit: a level, a challenge or a knowledge can each change what the others show.</summary>
    public void Changed()
    {
        foreach (WayRow way in Ways)
        {
            way.Refresh();
        }

        edited();
    }

    public void Select(WayRow way) => Selected?.Invoke(way);
}
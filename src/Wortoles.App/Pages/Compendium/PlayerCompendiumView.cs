using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;

namespace Wortoles.App.Pages.Compendium;

/// <summary>One player's <see cref="PlayerCompendium"/> as tabs of rows.</summary>
public sealed class PlayerCompendiumView : IPlayerScoped
{
    private readonly Player player;
    private readonly PlayerCompendium compendium;
    private readonly Action edited;

    public PlayerCompendiumView(Player player, GameCatalog catalog, IItemIconProvider icons, Action edited)
    {
        this.player = player;
        compendium = player.Compendium!;
        this.edited = edited;
        Tabs = [.. catalog.Tools.Select(t => new CompendiumTab(t, this, catalog, icons))];
    }

    public int PlayerUid => player.PlayerUid;
    public string Name => player.Name;
    public IReadOnlyList<CompendiumTab> Tabs { get; }

    /// <summary>Whether the save keeps a list of the tabs the game has open (older saves may not).</summary>
    public bool HasTools => compendium.UnlockedTools is not null;

    /// <summary>Whether the game shows the tab of <paramref name="tool"/> (a closed one is a "?" there).</summary>
    public bool IsToolUnlocked(string tool) => compendium.IsToolUnlocked(tool);

    public void SetToolUnlocked(string tool, bool unlocked)
    {
        if (HasTools && unlocked != IsToolUnlocked(tool))
        {
            compendium.SetToolUnlocked(tool, unlocked);
            edited();
        }
    }

    public RecipeState StateOf(string item) => compendium.StateOf(item);

    public bool IsCrafted(Recipe recipe) => compendium.IsCrafted(recipe);

    public bool CanHide(string tool) => compendium.CanHide(tool);

    public void SetState(RecipeRow row, RecipeState state)
    {
        compendium.SetState(row.Recipe.Item, state);
        Done();
    }

    /// <summary>Sets the state of many rows at once.</summary>
    public void SetMany(IEnumerable<RecipeRow> rows, RecipeState state)
    {
        compendium.SetMany(rows.Select(r => r.Recipe), state);
        Done();
    }

    /// <summary>Re-reads every built row and the progress counters.</summary>
    public void Refresh()
    {
        foreach (CompendiumTab tab in Tabs)
        {
            Refresh(tab.BuiltRows);
            tab.NotifyProgress();
        }
    }

    /// <summary>Brings rows in line with the state: their state, and the reason they cannot be learned or forgotten.</summary>
    public void Refresh(IEnumerable<RecipeRow> rows)
    {
        foreach (RecipeRow row in rows)
        {
            row.State = StateOf(row.Recipe.Item);
            row.Why = row.IsLearned ? compendium.WhyNotForget(row.Recipe) : compendium.WhyNotLearn(row.Recipe);
        }
    }

    private void Done()
    {
        Refresh();
        edited();
    }
}
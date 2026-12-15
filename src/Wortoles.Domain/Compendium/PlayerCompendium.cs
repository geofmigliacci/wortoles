using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;

namespace Wortoles.Domain.Compendium;

/// <summary>
/// A player's Compendium: <c>Status</c> holds the recipes it lists (an absent one is <see cref="RecipeState.Unknown"/>), <c>Crafted</c> what was
/// crafted at least once and, as the game marks it the same way, the knowledge learned; <c>UnlockedTools</c> the tabs the game shows (a closed one
/// is a "?"), null when the save does not store it.
/// </summary>
public sealed class PlayerCompendium
{
    private readonly Player player;
    private readonly GameCatalog data;
    private readonly Dictionary<string, RecipeState> status;
    private readonly HashSet<string> crafted;
    private readonly List<string>? tools;

    internal PlayerCompendium(Player player, GameCatalog data, Dictionary<string, RecipeState> status, HashSet<string> crafted, List<string>? tools)
    {
        this.player = player;
        this.data = data;
        this.status = status;
        this.crafted = crafted;
        this.tools = tools;
    }

    public IReadOnlyDictionary<string, RecipeState> Status => status;
    public IReadOnlySet<string> Crafted => crafted;
    public IReadOnlyList<string>? UnlockedTools => tools;

    /// <summary>Whether the game can hide the tab of <paramref name="tool"/>: every tab but Knowledge, in a save that lists the open ones.</summary>
    public bool CanHide(string tool) => tools is not null && tool != CompendiumRules.KnowledgeTool;

    /// <summary>Whether it was crafted at least once; a knowledge is never crafted.</summary>
    public bool IsCrafted(Recipe recipe) => !IsKnowledge(recipe.Item) && crafted.Contains(recipe.Item);

    public RecipeState StateOf(string item) => status.GetValueOrDefault(item);

    public string? WhyNotLearn(Recipe recipe) => CompendiumRules.WhyNotLearn(recipe, status, id => NameOf(id) + TabOf(id, recipe.Tool));

    public string? WhyNotForget(Recipe recipe) => CompendiumRules.WhyNotForget(recipe, data.Recipes, status, NameOf);

    /// <summary>
    /// Sets one recipe's state; Unknown takes it off the list. A knowledge also goes in or out of the player's learned list, as the game keeps both.
    /// Learning a recipe before the ones it requires is refused; forgetting is not checked, so that a whole tab can be reset in any order.
    /// </summary>
    public void SetState(string item, RecipeState state)
    {
        if (state == RecipeState.Learned && data.Recipes.FirstOrDefault(r => r.Item == item) is { } recipe && WhyNotLearn(recipe) is { } why)
        {
            throw new InvalidOperationException(why);
        }

        Store(item, state);
        if (data.Recipes.Any(r => r.Item == item && r.Tool == CompendiumRules.KnowledgeTool))
        {
            player.Remember(item, state == RecipeState.Learned);
        }
    }

    /// <summary>Sets many recipes at once. Learning goes in passes so a recipe can follow the one it requires; what cannot be learned is left.</summary>
    public void SetMany(IEnumerable<Recipe> recipes, RecipeState state)
    {
        List<Recipe> list = [.. recipes];
        bool progressed = true;
        while (progressed)
        {
            progressed = false;
            foreach (Recipe recipe in list.Where(r => StateOf(r.Item) != state))
            {
                if (state == RecipeState.Learned && WhyNotLearn(recipe) is not null)
                {
                    continue;
                }

                SetState(recipe.Item, state);
                progressed = true;
            }
        }
    }

    /// <summary>Whether the game shows the tab of <paramref name="tool"/>; true when the save keeps no list.</summary>
    public bool IsToolUnlocked(string tool) => tools?.Contains(tool) ?? true;

    /// <summary>Opens or closes a tool's tab. Other entries of the list (station upgrades, placeables) are kept as they are.</summary>
    public void SetToolUnlocked(string tool, bool unlocked)
    {
        if (string.IsNullOrWhiteSpace(tool))
        {
            throw new ArgumentException("A tool id is required.", nameof(tool));
        }

        if (tools is null)
        {
            throw new NotSupportedException("This save has no list of unlocked tools.");
        }

        if (unlocked && !tools.Contains(tool))
        {
            tools.Add(tool);
        }
        else if (!unlocked)
        {
            _ = tools.RemoveAll(t => t == tool);
        }
    }

    internal void Store(string item, RecipeState state)
    {
        if (string.IsNullOrWhiteSpace(item) || !Enum.IsDefined(state))
        {
            throw new ArgumentException("A recipe id and a known state are required.", nameof(item));
        }

        if (state == RecipeState.Unknown)
        {
            _ = status.Remove(item);
        }
        else
        {
            status[item] = state;
        }

        // Learning in the game also flags the knowledge as crafted; without the flag the Compendium still asks to learn it for what follows.
        if (IsKnowledge(item))
        {
            _ = state == RecipeState.Learned ? crafted.Add(item) : crafted.Remove(item);
        }
    }

    /// <summary>Knowledge of any tab or Way: the game's <c>Command</c> items.</summary>
    private bool IsKnowledge(string item) => data.Find(item)?.Type == "Command";

    private string NameOf(string item) => data.Find(item)?.Name ?? item;

    /// <summary>Where to learn <paramref name="item"/> when it is not on the tab <paramref name="asking"/> for it; empty when it is.</summary>
    private string TabOf(string item, string asking) =>
        data.Recipes.FirstOrDefault(r => r.Item == item) is { } other && other.Tool != asking && data.Tools.FirstOrDefault(t => t.Id == other.Tool) is { } tab
            ? $" ({tab.Name} tab)"
            : string.Empty;
}
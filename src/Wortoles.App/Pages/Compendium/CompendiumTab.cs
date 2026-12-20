using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.Domain;
using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Compendium;

/// <summary>One Compendium tab of a player: its recipes grouped in sections, and how many are learned.</summary>
public partial class CompendiumTab : ObservableObject
{
    private readonly PlayerCompendiumView player;
    private readonly GameCatalog catalog;
    private readonly IItemIconProvider icons;
    private List<RecipeRow>? rows;
    private List<RecipeSection>? sections;

    public CompendiumTab(Tool tool, PlayerCompendiumView player, GameCatalog catalog, IItemIconProvider icons)
    {
        Tool = tool;
        this.player = player;
        this.catalog = catalog;
        this.icons = icons;
        Recipes = [.. catalog.Recipes.Where(r => r.Tool == tool.Id)];
        Icon = catalog.Find(tool.Id) is { } item ? icons.GetIcon(item) : null;
    }

    public Tool Tool { get; }
    public string Name => Tool.Name;

    /// <summary>Whether the game can hide this tab: every tab but Knowledge, in a save that lists the open ones.</summary>
    public bool CanDiscover => player.CanHide(Tool.Id);

    /// <summary>Whether the game shows this tab; a closed one is a "?" there, whatever its recipes' state.</summary>
    public bool IsDiscovered
    {
        get => !CanDiscover || player.IsToolUnlocked(Tool.Id);
        set
        {
            if (CanDiscover && value != IsDiscovered)
            {
                player.SetToolUnlocked(Tool.Id, value);
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsHidden));
            }
        }
    }

    public bool IsHidden => !IsDiscovered;

    /// <summary>The tool's own item icon (anvil, cooking pot ...), as the game shows it on the tab.</summary>
    public IImage? Icon { get; }
    public IReadOnlyList<Recipe> Recipes { get; }

    /// <summary>The shown headings and rows as one list, so that the view can build only what is on screen.</summary>
    public ObservableCollection<CompendiumEntry> Items { get; } = [];

    /// <summary>The rows, built when the tab is first shown (a tab can hold 200 recipes).</summary>
    public IReadOnlyList<RecipeRow> Rows => rows ??= Build();

    public int LearnedCount => Recipes.Count(r => player.StateOf(r.Item) == RecipeState.Learned);
    public int Total => Recipes.Count;
    public double Percent => Total == 0 ? 0 : 100.0 * LearnedCount / Total;
    public string ProgressText => $"{LearnedCount}/{Total} learned";

    /// <summary>The built rows, or none before the tab was shown.</summary>
    public IReadOnlyList<RecipeRow> BuiltRows => rows ?? [];

    /// <summary>Shows the rows for a search text and the two "hide" switches; "hide unknown" hides the dimmed recipes and keeps the ones known from the start.</summary>
    public void Filter(string search, bool hideUnknown, bool hideLearned)
    {
        string text = search.Trim();
        sections ??= [.. Rows.GroupBy(r => r.Recipe.Group).Select(g => new RecipeSection(g.Key is null ? "Other" : catalog.GroupName(g.Key), [.. g]))];
        List<CompendiumEntry> shown = [];
        foreach (RecipeSection section in sections)
        {
            RecipeRow[] cards = [.. section.Rows.Where(r => (!hideUnknown || !r.IsDimmed) && (!hideLearned || !r.IsLearned) && (text.Length == 0 || r.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)))];
            if (cards.Length > 0)
            {
                shown.Add(section);
                shown.AddRange(cards);
            }
        }

        Items.Update(shown);
    }

    public void NotifyProgress()
    {
        OnPropertyChanged(nameof(LearnedCount));
        OnPropertyChanged(nameof(Percent));
        OnPropertyChanged(nameof(ProgressText));
    }

    private List<RecipeRow> Build()
    {
        List<RecipeRow> built = [.. Recipes.Select(r =>
        {
            IngredientRow[] ingredients = [.. r.Ingredients.Select(i => new IngredientRow(i.Item, NameOf(i.Item), i.Qty))];
            string cost = r.LearnCost.Count == 0 ? string.Empty : "Cost: " + string.Join(", ", r.LearnCost.Select(c => $"{c.Qty} {NameOf(c.Item)}"));
            return new RecipeRow(r, catalog.Find(r.Item), ingredients, cost, player.IsCrafted(r), player.StateOf(r.Item), player);
        })];
        foreach (RecipeRow row in built)
        {
            row.Icon = row.Item is null ? null : icons.GetIcon(row.Item);
            foreach (IngredientRow i in row.Ingredients)
            {
                i.Icon = catalog.Find(i.Item) is { } def ? icons.GetIcon(def) : null;
            }
        }

        player.Refresh(built);
        return built;
    }

    /// <summary>The game's name of an item; the id with its words apart when the game has no name for it (recipe scrolls).</summary>
    private string NameOf(string item) => catalog.Find(item)?.Name ?? Regex.Replace(item, "(?<=[a-z])(?=[A-Z])", " ");

    [RelayCommand]
    private void LearnAll()
    {
        IsDiscovered = true;
        player.SetMany(Rows, RecipeState.Learned);
    }

    [RelayCommand]
    private void UnlockAll()
    {
        IsDiscovered = true;
        player.SetMany(Rows.Where(r => r.IsUnknown), RecipeState.Unlocked);
    }

    [RelayCommand]
    private void ResetAll() => player.SetMany(Rows, RecipeState.Unknown);
}
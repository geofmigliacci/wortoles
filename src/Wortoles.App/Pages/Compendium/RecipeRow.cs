using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Compendium;

/// <summary>A recipe or knowledge of the Compendium for the selected player: what it makes, what it needs, and its state.</summary>
public partial class RecipeRow : CompendiumEntry
{
    private readonly PlayerCompendiumView player;
    [ObservableProperty] private IImage? icon;

    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsLearned), nameof(IsUnknown), nameof(IsDimmed), nameof(LearnText), nameof(LockText), nameof(CanLock), nameof(Note), nameof(ShowNote))]
    private RecipeState state;

    /// <summary>Why this recipe cannot be learned (a prerequisite) or forgotten (another one needs it); null when it can.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsBlocked), nameof(Note), nameof(ShowNote))] private string? why;

    public RecipeRow(Recipe def, Item? item, IReadOnlyList<IngredientRow> ingredients, string costText, bool crafted, RecipeState state, PlayerCompendiumView player)
    {
        Recipe = def;
        Item = item;
        Name = item?.Name ?? def.Item;
        Ingredients = ingredients;
        CostText = costText;
        Crafted = crafted;
        this.player = player;
        this.state = state;
    }

    public Recipe Recipe { get; }
    public Item? Item { get; }
    public override string Name { get; }
    public string? Description => Item?.Description;
    public IReadOnlyList<IngredientRow> Ingredients { get; }
    public bool HasIngredients => Ingredients.Count > 0;
    public string CostText { get; }
    public bool Crafted { get; }

    public bool IsLearned => State == RecipeState.Learned;
    public bool IsUnknown => State == RecipeState.Unknown;
    public bool IsBlocked => Why is not null;
    public bool CanLock => State != RecipeState.Learned;
    public string LearnText => IsLearned ? "Forget" : "Learn";
    public string LockText => IsUnknown ? "Unlock" : "Lock";

    /// <summary>Unknown and not known from the start: the game would show it as "????", so the tile is dimmed.</summary>
    public bool IsDimmed => IsUnknown && !Recipe.AvailableFromStart;

    /// <summary>The line under the name: why it cannot be learned or forgotten, and what the save says about it.</summary>
    public string? Note => string.Join(" · ", new[] { Why, IsUnknown && Recipe.AvailableFromStart ? "Known from the start" : null, Crafted ? "Crafted" : null }.OfType<string>()) is { Length: > 0 } note ? note : null;

    public bool ShowNote => Note is not null;

    [RelayCommand(CanExecute = nameof(CanLearn))]
    private void Learn() => player.SetState(this, IsLearned ? RecipeState.Unlocked : RecipeState.Learned);

    private bool CanLearn() => !IsBlocked;

    [RelayCommand(CanExecute = nameof(CanLock))]
    private void Lock() => player.SetState(this, IsUnknown ? RecipeState.Unlocked : RecipeState.Unknown);

    partial void OnWhyChanged(string? value) => LearnCommand.NotifyCanExecuteChanged();

    partial void OnStateChanged(RecipeState value) => LockCommand.NotifyCanExecuteChanged();
}
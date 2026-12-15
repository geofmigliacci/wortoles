namespace Wortoles.Domain.Compendium;

/// <summary>What a save says about a Compendium recipe: absent from <c>recipeStatus</c> (unknown), found but not learned yet (unlocked), or learned.</summary>
public enum RecipeState
{
    Unknown,
    Unlocked,
    Learned,
}
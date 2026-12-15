namespace Wortoles.Domain.GameData;

/// <summary>
/// One row of the game's <c>craft</c> sheet, what the Compendium lists: <c>Item</c> is what it makes, <c>Tool</c> the tab it is on, <c>Group</c> its section (an <c>icon</c> sheet id, null for a few),
/// <c>Require</c> the recipes to learn first, <c>LearnCost</c> usually one or more <c>Knowledge</c> points.
/// </summary>
public sealed record Recipe(string Item, string Tool, string? Group, int JobLevel, IReadOnlyList<RecipeItem> Ingredients, IReadOnlyList<RecipeItem> LearnCost, IReadOnlyList<string> Require)
{
    /// <summary>
    /// Assumption, not verified in the game: a recipe with no cost, no prerequisite and a first-level job is known from the start, so the save may not list it.
    /// (Saves show such recipes as crafted without a <c>recipeStatus</c> entry.)
    /// </summary>
    public bool AvailableFromStart => LearnCost.Count == 0 && Require.Count == 0 && JobLevel <= 1;
}
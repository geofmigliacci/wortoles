namespace Wortoles.Domain.GameData;

/// <summary>A quantity of an item: an ingredient of a recipe, or what learning it costs.</summary>
public sealed record RecipeItem(string Item, int Qty);
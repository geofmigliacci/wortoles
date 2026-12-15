namespace Wortoles.App.Pages.Compendium;

/// <summary>A titled group of recipes of a tab ("Misc", "Advanced knowledge").</summary>
public sealed class RecipeSection(string name, IReadOnlyList<RecipeRow> rows) : CompendiumEntry
{
    public override string Name { get; } = name;
    public IReadOnlyList<RecipeRow> Rows { get; } = rows;
}
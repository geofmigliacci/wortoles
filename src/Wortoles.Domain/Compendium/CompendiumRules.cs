using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Compendium;

public static class CompendiumRules
{
    /// <summary>The tab of the knowledge the player buys with Knowledge points. A learned one is also listed in the player's <c>learntMeta</c>, like the Ways' knowledge.</summary>
    public const string KnowledgeTool = "Knowledge";

    /// <summary>The wallet resource that pays for learning (the game's own cost; this editor shows it but does not charge it).</summary>
    public const string PointsItem = "Knowledge";

    public static RecipeState StateOf(IReadOnlyDictionary<string, RecipeState> status, string item) => status.GetValueOrDefault(item);

    /// <summary>Null when <paramref name="recipe"/> may be learned, otherwise why not (a prerequisite that is not learned).</summary>
    public static string? WhyNotLearn(Recipe recipe, IReadOnlyDictionary<string, RecipeState> status, Func<string, string> nameOf)
    {
        string? missing = recipe.Require.FirstOrDefault(r => StateOf(status, r) != RecipeState.Learned);
        return missing is null ? null : $"Requires {nameOf(missing)}";
    }

    /// <summary>Null when <paramref name="recipe"/> may be forgotten, otherwise why not (a learned recipe needs it).</summary>
    public static string? WhyNotForget(Recipe recipe, IEnumerable<Recipe> all, IReadOnlyDictionary<string, RecipeState> status, Func<string, string> nameOf)
    {
        Recipe? dependent = all.FirstOrDefault(r => r.Require.Contains(recipe.Item) && StateOf(status, r.Item) == RecipeState.Learned);
        return dependent is null ? null : $"{nameOf(dependent.Item)} needs it";
    }
}
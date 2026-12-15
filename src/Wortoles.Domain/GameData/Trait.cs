namespace Wortoles.Domain.GameData;

/// <summary>One row of the game's <c>trait</c> sheet. <c>MaxLevel</c> is 0 for traits that do not level up; a profession (<c>IsJob</c>) is a trait too.</summary>
public sealed record Trait(string Id, string Name, string? Description, int MaxLevel, bool Removable, IReadOnlyList<string> CantBeWith, IReadOnlyDictionary<string, double>? Vars = null, IReadOnlyList<IReadOnlyDictionary<string, double>>? LevelVars = null, bool IsJob = false)
{
    private static readonly Dictionary<string, string> NoAttributes = [];

    /// <summary>The plain-text description at <paramref name="level"/>, its placeholders filled with that level's values (traits that level up list one value per level).</summary>
    public string? DescriptionAt(int level)
    {
        IReadOnlyDictionary<string, double>? atLevel = LevelVars is { Count: > 0 } v ? v[Math.Clamp(level - 1, 0, v.Count - 1)] : null;
        return GameText.PlainText(GameText.Fill(Description, k => atLevel?.GetValueOrDefault(k, double.NaN) is { } n && !double.IsNaN(n) ? n : Vars?.GetValueOrDefault(k), NoAttributes));
    }
}
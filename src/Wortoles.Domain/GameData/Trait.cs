namespace Wortoles.Domain.GameData;

/// <summary>One row of the game's <c>trait</c> sheet. <c>MaxLevel</c> is 0 for traits that do not level up; a profession (<c>IsJob</c>) is a trait too. <c>FirstLevel</c> is the lowest level as the save counts it: 1 for a profession, 0 for a war horse's trait, whose four levels are 0 to 3. <c>HorseOnly</c> is one the game gives to war horses, which get no other.</summary>
public sealed record Trait(string Id, string Name, string? Description, int MaxLevel, bool Removable, IReadOnlyList<string> CantBeWith, IReadOnlyDictionary<string, double>? Vars = null, IReadOnlyList<IReadOnlyDictionary<string, double>>? LevelVars = null, bool IsJob = false, int FirstLevel = 1, bool HorseOnly = false)
{
    private static readonly Dictionary<string, string> NoAttributes = [];

    /// <summary>The plain-text description at <paramref name="level"/>, its placeholders filled with that level's values (traits that level up list one value per level).</summary>
    public string? DescriptionAt(int level)
    {
        IReadOnlyDictionary<string, double>? atLevel = LevelVars is { Count: > 0 } v ? v[Math.Clamp(level - FirstLevel, 0, v.Count - 1)] : null;
        return GameText.PlainText(GameText.Fill(Description, k => GameText.NumbersOf(atLevel)(k) ?? GameText.NumbersOf(Vars)(k), NoAttributes));
    }
}
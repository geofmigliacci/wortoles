namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>The game's texts in one language, by sheet and id as in its data file.</summary>
public interface IGameTexts
{
    /// <summary>A two-letter ISO 639-1 code.</summary>
    string Language { get; }

    /// <summary>What was wrong with the copies tried before this one; null when the game's usual copy was read.</summary>
    string? Problem { get; }

    /// <summary>True when there is nothing to translate with.</summary>
    bool IsEmpty { get; }

    /// <summary>The names that <c>[Tag]</c> markers stand for: attributes, then statuses, then items, then icons, then skills (first match wins).</summary>
    IReadOnlyDictionary<string, string> Names { get; }

    /// <summary>The entries of a sheet; none when the sheet is missing.</summary>
    IReadOnlyCollection<GameTextEntry> Sheet(string sheet);

    GameTextEntry? Find(string sheet, string id);

    /// <summary>The title of the reward a Way gives at <paramref name="level"/>; null when it has none.</summary>
    string? RewardTitle(string way, int level);
}
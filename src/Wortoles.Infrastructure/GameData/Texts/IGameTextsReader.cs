using Wortoles.Infrastructure.Pak;

namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>Finds and reads the game's texts.</summary>
public interface IGameTextsReader
{
    /// <summary>The texts in <paramref name="language"/> (a two-letter ISO 639-1 code), from the first place that has a readable copy; empty ones, in the French of the data file, when none has.</summary>
    IGameTexts Read(IPakArchive res, string gameDir, string language);
}
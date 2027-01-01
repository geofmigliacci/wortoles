using System.Xml.Linq;

using Wortoles.Infrastructure.Pak;

namespace Wortoles.Infrastructure.GameData.Texts;

public sealed class GameTextsReader : IGameTextsReader
{
    public IGameTexts Read(IPakArchive res, string gameDir, string language)
    {
        List<string> problems = [];
        foreach (GameTextsSource source in Sources(res, gameDir, $"export_{language}.xml"))
        {
            try
            {
                if (source.Read() is not { } bytes)
                {
                    problems.Add($"{source.Name}: missing");
                    continue;
                }

                using MemoryStream ms = new(bytes);
                string? problem = problems.Count == 0 ? null : string.Join("; ", [.. problems, $"{source.Name}: used"]);
                GameTexts texts = new(language, XDocument.Load(ms), problem);
                if (!texts.IsEmpty)
                {
                    return texts;
                }

                problems.Add($"{source.Name}: holds no text");
            }
            catch (Exception e)
            {
                // Only names and descriptions are at stake: whatever is wrong with one copy, the next one is tried.
                problems.Add($"{source.Name}: {e.GetType().Name}, {e.Message}");
            }
        }

        return GameTexts.None(string.Join("; ", problems));
    }

    /// <summary>Where a copy of the texts can be: the game reads the one in <c>res.pak</c>; the others are for an install whose <c>res.pak</c> was changed.</summary>
    private static IEnumerable<GameTextsSource> Sources(IPakArchive res, string gameDir, string file)
    {
        string inPak = "lang/" + file;
        yield return new GameTextsSource("res.pak", () => res.Contains(inPak) ? res.Read(inPak) : null);
        foreach (string path in Directory.GetFiles(gameDir, "*.pak").Where(p => !Path.GetFileName(p).Equals("res.pak", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal))
        {
            yield return new GameTextsSource(Path.GetFileName(path), () => new PakArchive(path) is var pak && pak.Contains(inPak) ? pak.Read(inPak) : null);
        }

        foreach (string loose in new[] { inPak, "res/" + inPak, file, "base/" + file })
        {
            string path = Path.Combine(gameDir, loose);
            yield return new GameTextsSource(loose, () => File.Exists(path) ? File.ReadAllBytes(path) : null);
        }
    }
}
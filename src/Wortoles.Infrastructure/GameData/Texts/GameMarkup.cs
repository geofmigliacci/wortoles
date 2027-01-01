using System.Text.RegularExpressions;

namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>The markup in the game's texts, the same in its data file and in its translations.</summary>
internal static class GameMarkup
{
    private static readonly Dictionary<string, string> IconWords = new(StringComparer.Ordinal)
    {
        ["ap"] = "Valour Points",
        ["apt"] = "Temporary Valour Points",
        ["happy"] = "Happiness",
        ["food"] = "food",
        ["gold"] = "Krowns",
        ["TavernPrestige"] = "Prestige",
    };

    /// <summary>The text without its markup; null when nothing is left.</summary>
    public static string? Clean(string? text)
    {
        string? plain = text is null ? null : Regex.Replace(NameIcons(text), @"\s*<extra>.*?</extra>|<[^>]+>", string.Empty, RegexOptions.Singleline).Trim(); // extra: the damage the game works out in a fight
        return string.IsNullOrEmpty(plain) ? null : plain;
    }

    /// <summary>The game draws some words as an icon, "gain (icon) 1": they are written out, unless the text says them itself right after.</summary>
    private static string NameIcons(string text)
    {
        text = Regex.Replace(text, @"<(ap|apt|happy|food|gold|TavernPrestige)>(.*?)</\1>(?!\s*(?:\w+\s+)?\[?(?:Valour|ActionPoint|Happiness|food))", m =>
        {
            string amount = m.Groups[2].Value.Trim();
            bool isNumber = !Regex.Replace(amount, "<[^>]+>|::.*?::", string.Empty).Any(char.IsLetter);
            return isNumber ? $"{amount} {IconWords[m.Groups[1].Value]}".TrimStart() : amount;
        });
        text = Regex.Replace(text, @"<img src=""/?(?:icon|item)/(\w+)""/>\s*(::\w+::|\d+)(?!\s*(?:[\[A-Z-]|patrons))", "$2 [$1]");
        return Regex.Replace(text, @"<(item|skill)>(\w+)</\1>", "[$2]");
    }
}
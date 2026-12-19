using System.Globalization;
using System.Text.RegularExpressions;

namespace Wortoles.Domain.GameData;

public static partial class GameText
{
    /// <summary>Game text for a tooltip: leftover <c>::value::</c> tokens become X, <c>[DMG]</c>-style markers lose their brackets, what only a fight decides, "(maximum 50%, currently N)", is dropped.</summary>
    public static string? PlainText(string? text)
    {
        if (text is null)
        {
            return null;
        }

        string plain = Value().Replace(text, "X");
        plain = Current().Replace(plain, string.Empty);
        return Marker().Replace(plain, m => m.Groups[1].Value == "DMG" ? "damage" : m.Groups[1].Value);
    }

    /// <summary>Fills <c>::value::</c> with one number; see the overload that takes a lookup.</summary>
    public static string? Fill(string? text, double? value, IReadOnlyDictionary<string, string> names) =>
        Fill(text, k => k == "value" ? value : null, names);

    /// <summary>
    /// Fills <c>::name::</c> from <paramref name="number"/> (<c>percent</c> and <c>percent_value</c> look up <c>value</c> and add %, <c>percent_value2</c> looks up <c>value2</c>) and <c>[Tag]</c> from <paramref name="names"/>, else from <paramref name="number"/>.
    /// Tokens without a known source stay as written, except the two the game decides per unit (<c>werewolfKind</c>, <c>target</c>).
    /// </summary>
    public static string? Fill(string? text, Func<string, double?> number, IReadOnlyDictionary<string, string> names)
    {
        if (text is null)
        {
            return null;
        }

        text = text.Replace("::werewolfKind::", "werewolf", StringComparison.Ordinal).Replace("::target::", "another unit", StringComparison.Ordinal);
        text = Regex.Replace(text, @"::(\w+)(?:\(([^)]*)\))?::", m =>
        {
            string token = m.Groups[1].Value;
            string[] args = m.Groups[2].Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            bool percent = token == "percent" || token.StartsWith("percent_", StringComparison.Ordinal) || args.Contains("%");
            string key = token == "levelAttribute" && args.Length > 0 ? "attr:" + args[0] : token == "percent" ? "value" : token.StartsWith("percent_", StringComparison.Ordinal) ? token["percent_".Length..] : token;
            if (token == "levelAttribute" && args.Length == 0 || number(key) is not { } v)
            {
                return m.Value;
            }

            v = args.Contains("us") ? Math.Abs(v) : v;
            string n = (args.Contains("s") && v >= 0 ? "+" : string.Empty) + v.ToString("0.##", CultureInfo.InvariantCulture);
            return percent ? n + "%" : n;
        });
        text = Regex.Replace(text, @"\[(\w+)\]", m => names.TryGetValue(m.Groups[1].Value, out string? name) ? name
            : number(m.Groups[1].Value)?.ToString("0.##", CultureInfo.InvariantCulture) ?? m.Value);
        return Regex.Replace(text, @"(?<![\d.,])1 ((?:\w+ )?)(Valour Point|Krown)s\b", "1 $1$2");
    }

    /// <summary>A lookup that knows when a number is missing, which <c>GetValueOrDefault</c> would show as 0.</summary>
    public static Func<string, double?> NumbersOf(IReadOnlyDictionary<string, double>? vars) => k => vars is not null && vars.TryGetValue(k, out double v) ? v : null;

    [GeneratedRegex(@"::\w+::")]
    private static partial Regex Value();

    [GeneratedRegex(@"\s*\([^()]*\b[Cc]urrent(?:ly)?\b[^()]*\)")]
    private static partial Regex Current();

    [GeneratedRegex(@"\[(\w+)\]")]
    private static partial Regex Marker();
}
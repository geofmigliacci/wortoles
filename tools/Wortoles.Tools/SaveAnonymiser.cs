using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using Wortoles.Format.Container;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Tools;

/// <summary>Replaces who played a save with placeholders, so it can be committed as a test fixture.</summary>
public static class SaveAnonymiser
{
    /// <summary>Writes an anonymised copy of <paramref name="input"/>. Never overwrites a file.</summary>
    public static void Run(string input, string output)
    {
        SaveContainer container = new();
        byte[] clean = container.Write(Anonymise(container.Read(File.ReadAllBytes(input))));
        using FileStream file = new(output, FileMode.CreateNew);
        file.Write(clean);
    }

    /// <summary>Account ids become S00000001..N, player names Player1..N and the save name "Save".</summary>
    public static SaveFile Anonymise(SaveFile save)
    {
        IdentityRewriter document = new(save, new ObjectWalker());
        Dictionary<string, string> names = [];
        Dictionary<string, string> ids = [];
        foreach ((string id, string? name) in document.Identities)
        {
            ids.TryAdd(id, $"S{ids.Count + 1:D8}");
            if (!string.IsNullOrEmpty(name))
            {
                // Player N goes with account id S0000000N.
                names.TryAdd(name, $"Player{int.Parse(ids[id].AsSpan(1), CultureInfo.InvariantCulture)}");
            }
        }

        SaveFile clean = document.Replace(ids, names, "Save");
        Check(clean, ids, names, document.SaveNames);
        return clean;
    }

    /// <summary>
    /// The result must still read as a save and hold none of the old ids or names, nor another save.
    /// It looks at the bytes itself rather than trust the code that edited them.
    /// </summary>
    private static void Check(SaveFile clean, Dictionary<string, string> ids, Dictionary<string, string> names, IReadOnlyList<string> saveNames)
    {
        new ObjectWalker().Walk(clean.Body);

        string text = Encoding.Latin1.GetString(clean.Header) + Encoding.Latin1.GetString(clean.Body);
        bool idLeft = ids.Keys.Except(ids.Values).Any(id => text.Contains(id, StringComparison.Ordinal));
        bool nameLeft = names.Keys.Except(names.Values).Any(name =>
            Holds(clean.Body, EditPlan.WStr(name)) || Holds(clean.Body, Encoding.UTF8.GetBytes($">{name}</font>")));
        // A name in a log line that belongs to no player object would otherwise slip through.
        nameLeft |= Regex.Matches(Encoding.UTF8.GetString(clean.Body), "<font color=\"#[0-9A-Fa-f]{6}\">([^<]*)</font>")
            .Any(m => !Regex.IsMatch(m.Groups[1].Value, "^Player[0-9]+$"));
        bool saveNameLeft = saveNames.Any(name => name is not ("" or "Save") && Holds(clean.Body, EditPlan.WStr(name)));
        // An embedded save is compressed, so none of the checks above can see into it.
        bool embedded = Holds(clean.Body, "WTA5"u8);
        string? left = idLeft ? "an old account id" : nameLeft ? "an old player name" : saveNameLeft ? "the old save name" : embedded ? "another save inside it" : null;
        if (left is not null)
        {
            throw new InvalidOperationException($"The result still holds {left}: nothing was written.");
        }
    }

    private static bool Holds(byte[] data, ReadOnlySpan<byte> pattern) => data.AsSpan().IndexOf(pattern) >= 0;
}
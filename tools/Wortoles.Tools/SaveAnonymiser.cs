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

    /// <summary>Account ids become S00000001..N, player names Player1..N, the save name "Save", the troop "Troop" and its characters N0001..N.</summary>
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

        SaveFile clean = document.Replace(ids, names, "Save", "Troop");
        clean.Body = RenameCharacters(clean.Body);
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

    /// <summary>
    /// Replaces the name of everyone who was ever in the party, which a player may have chosen, wherever the save writes it: on its own or in a text.
    /// The new name takes as many bytes, so nothing else moves. A name that is also a kind of the game, such as Pony, stays.
    /// </summary>
    private static byte[] RenameCharacters(byte[] body)
    {
        SaveGraph graph = new(new ObjectWalker().Walk(body, new HashSet<string> { "*" }));
        HashSet<int> members = [.. graph.OfClass(SaveClasses.Player).SelectMany(p => graph.FollowAll(p, "allUnits")).Select(u => u.Uid)];
        HashSet<string> kinds = [.. graph.Walk.Objects.Select(o => o.Get<string>("kind")).OfType<string>()];
        string[] names =
        [
            .. graph.OfClass(SaveClasses.Unit).Where(u => members.Contains(u.Uid) || u.Get<float>("playerJoinedTime") > 0).Select(u => u.Get<string>("name"))
                // Someone who left may only be named where a dialog says who suggested a choice.
                .Concat(Regex.Matches(Encoding.UTF8.GetString(body), @"<comment>[^<]* ([^ <]+)\.</comment>").Select(m => m.Groups[1].Value))
                .OfType<string>().Where(n => n.Length > 0 && !kinds.Contains(n)).Distinct(),
        ];

        byte[] renamed = [.. body];
        for (int i = 0; i < names.Length; i++)
        {
            byte[] old = Encoding.UTF8.GetBytes(names[i]);
            string number = (i + 1).ToString(CultureInfo.InvariantCulture);
            if (number.Length >= old.Length)
            {
                throw new InvalidOperationException("A character's name is too short to replace: nothing was written.");
            }

            byte[] placeholder = Encoding.UTF8.GetBytes("N" + number.PadLeft(old.Length - 1, '0'));
            for (int from = 0, at; (at = body.AsSpan(from).IndexOf(old)) >= 0; from += at + 1)
            {
                if (IsWord(body, from + at, old.Length))
                {
                    placeholder.CopyTo(renamed, from + at);
                }
            }
        }

        return renamed;
    }

    /// <summary>
    /// Whether the bytes are a whole word: no letter touches them, other than the length the save writes before a string.
    /// ponytail: a name that ends a text of 31 bytes or more, with no full stop, is missed when the next string's length looks like a letter.
    /// </summary>
    private static bool IsWord(byte[] body, int at, int length)
    {
        int end = at + length;
        bool starts = !IsLetter(body[at - 1]) || IsText(body, at, body[at - 1] - 1);

        // A length below 32 is no character of a text, so it can only be where a string starts.
        bool ends = end == body.Length || !IsLetter(body[end])
            || Enumerable.Range(0, Math.Max(0, 31 - length)).Any(back => body[at - back - 1] == length + back + 1 && IsText(body, at - back, length + back));
        return starts && ends;
    }

    private static bool IsLetter(byte b) => b >= 0x80 || char.IsAsciiLetterOrDigit((char)b) || b == '_';

    private static bool IsText(byte[] body, int start, int length) =>
        length > 0 && start + length <= body.Length && body.AsSpan(start, length).IndexOfAnyInRange((byte)0, (byte)31) < 0;

    private static bool Holds(byte[] data, ReadOnlySpan<byte> pattern) => data.AsSpan().IndexOf(pattern) >= 0;
}
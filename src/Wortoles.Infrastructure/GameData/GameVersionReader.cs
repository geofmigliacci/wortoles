using System.Buffers.Binary;
using System.Text;
using System.Text.RegularExpressions;

using Wortoles.Format.HashLink;

namespace Wortoles.Infrastructure.GameData;

/// <summary>
/// Reads the version out of the game's compiled code, <c>hlboot.dat</c> (HashLink bytecode): no other file has it, and the exe carries none.
/// The code builds it once, as <c>VERSION = "" + GAME_VERSION + "." + revision</c>. The revision is found by the shape of those instructions, and
/// <c>GAME_VERSION</c> ("1.0") as the text just before the build time, which the class sets next. Anything unexpected gives null, never a guess.
/// </summary>
public sealed partial class GameVersionReader : IGameVersionReader
{
    private (string File, DateTime Written, string? Version)? last;

    /// <summary>The file is read again only when it changed: it is some 20 MB, and the version is asked at each refresh.</summary>
    public string? Read(string gameDir)
    {
        string file = Path.Combine(gameDir, "hlboot.dat");
        try
        {
            DateTime written = File.GetLastWriteTimeUtc(file);
            if (last is { } known && known.File == file && known.Written == written)
            {
                return known.Version;
            }

            string? version = File.Exists(file) ? Parse(File.ReadAllBytes(file)) : null;
            last = (file, written, version);
            return version;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return null;
        }
    }

    internal static string? Parse(ReadOnlySpan<byte> code)
    {
        if (code.Length < 24 || !code.StartsWith("HLB"u8))
        {
            return null;
        }

        // Wartales puts the file's size and a 16-byte hash before the standard header.
        int format = code[3];
        HashLinkReader at = new(code, BinaryPrimitives.ReadInt32LittleEndian(code[4..]) == code.Length ? 24 : 4);
        _ = at.Index(); // flags
        int ints = at.Index();
        int floats = at.Index();
        int strings = at.Index();
        int others = (format >= 5 ? 1 : 0) + 4 + (format >= 4 ? 1 : 0) + 1; // bytes; types, globals, natives, functions; constants; entry point
        for (int i = 0; i < others; i++)
        {
            _ = at.Index();
        }

        ReadOnlySpan<byte> intTable = at.Take(4L * ints);
        _ = at.Take(8L * floats);
        string? main = MainVersion(ref at, strings);
        return main is not null && RevisionIndex(code, at.Position) is { } index && index >= 0 && index < ints
            ? $"{main}.{BinaryPrimitives.ReadInt32LittleEndian(intTable[(4 * index)..])}"
            : null;
    }

    /// <summary>The text before the build time in the table of texts, when it looks like a version; leaves the cursor after the table.</summary>
    private static string? MainVersion(ref HashLinkReader at, int count)
    {
        ReadOnlySpan<byte> data = at.Take(BinaryPrimitives.ReadInt32LittleEndian(at.Take(4)));
        string? found = null;
        string previous = string.Empty;
        int start = 0;
        for (int i = 0; i < count; i++)
        {
            int length = at.Index();
            if (length < 0 || start + (long)length > data.Length)
            {
                throw new InvalidDataException("A text ends outside the table.");
            }

            // Both are short, so the long texts are not decoded.
            string text = length <= 16 ? Encoding.UTF8.GetString(data.Slice(start, length)) : string.Empty;
            if (BuildTimeRegex().IsMatch(text) && MainVersionRegex().IsMatch(previous))
            {
                found = previous;
            }

            previous = text;
            start += length + 1;
        }

        return found;
    }

    /// <summary>Where the table of integers holds the revision; null unless the code has exactly one place that builds a version.</summary>
    private static int? RevisionIndex(ReadOnlySpan<byte> code, int from)
    {
        int? found = null;
        for (int next; (next = code[from..].IndexOf((byte)HashLinkOp.Field)) >= 0; from += next + 1)
        {
            if (MatchVersion(code, from + next) is { } index)
            {
                if (found is not null)
                {
                    return null;
                }

                found = index;
            }
        }

        return found;
    }

    /// <summary>The integer in <c>owner.field2 = text + owner.field1 + "." + integer</c>, when that is what the instructions at <paramref name="position"/> do.</summary>
    private static int? MatchVersion(ReadOnlySpan<byte> code, int position)
    {
        HashLinkReader at = new(code, position);
        if (!at.Op(HashLinkOp.Field, out int part, out int owner, out int mainField)
            || !Append(ref at, out int text, part, out int add)
            || !at.Op(HashLinkOp.GetGlobal, out int dot, out _) || dot != part
            || !Append(ref at, out int text2, part, out int add2) || text2 != text || add2 != add
            || !at.Op(HashLinkOp.LoadInt, out int number, out int index)
            || !at.Op(HashLinkOp.Ref, out int length, out int referred) || referred != number
            || !at.Call2(out int bytes, out _, out int a, out int b) || a != number || b != length
            || !at.Call2(out int digits, out _, out a, out b) || digits != part || a != bytes || b != number
            || !Append(ref at, out int text3, part, out int add3) || text3 != text || add3 != add
            || !at.Op(HashLinkOp.GetGlobal, out int owner2, out _) || owner2 != owner
            || !at.Op(HashLinkOp.SetField, out int target, out int versionField, out int value) || target != owner || value != text || versionField == mainField)
        {
            return null;
        }

        return index;
    }

    /// <summary><c>text = add(text, part)</c>.</summary>
    private static bool Append(ref HashLinkReader at, out int text, int part, out int add) => at.Call2(out text, out add, out int a, out int b) && a == text && b == part;

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}_\d{2}-\d{2}$")]
    private static partial Regex BuildTimeRegex();

    [GeneratedRegex(@"^\d+(\.\d+)+$")]
    private static partial Regex MainVersionRegex();
}
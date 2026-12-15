using System.Globalization;

namespace Wortoles.Format.Haxe;

/// <summary>
/// Reads Haxe's text serialization (text to a dynamic tree) (<c>haxe.Serializer</c>, https://haxe.org/manual/std-serialization.html): the format of the save header.
/// Data types only; types that need the game's classes (class instances, enums, custom, bytes) are refused.
/// </summary>
/// <remarks>
/// Results: null, <see cref="int"/>, <see cref="double"/>, <see cref="bool"/>, <see cref="string"/>, <see cref="DateTime"/>,
/// <see cref="List{T}"/> for arrays and lists, and <see cref="Dictionary{TKey, TValue}"/> for objects and maps (string, int or object keys).
/// </remarks>
internal sealed class HaxeReader
{
    private readonly string text;
    private readonly List<string> strings = [];
    private readonly List<object?> objects = [];
    private int pos;

    private HaxeReader(string text) => this.text = text;

    /// <summary>Reads one value from <paramref name="text"/>; throws <see cref="InvalidDataException"/> when it is truncated, malformed or of an unsupported type.</summary>
    public static object? Read(string text) => new HaxeReader(text).Value();

    private static T Remember<T>(List<T> cache, T value)
    {
        cache.Add(value);
        return value;
    }

    private static InvalidDataException Bad(string what, int at) => new($"Haxe data: {what} at {at}");

    private object? Value()
    {
        int at = pos;
        char tag = Next();
        switch (tag)
        {
            case 'n': return null;
            case 'z': return 0;
            case 't': return true;
            case 'f': return false;
            case 'k': return double.NaN;
            case 'm': return double.NegativeInfinity;
            case 'p': return double.PositiveInfinity;
            case 'i': return Int();
            case 'd': return Float();
            case 'y': return Remember(strings, Decode(Count(), ':'));
            case 'R': return Cached(strings, Int());
            case 'r': return Cached(objects, Int());
            case 'v': return Remember(objects, DateTime.ParseExact(Take(19), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
            case 'o': return Pairs(new Dictionary<string, object?>(), 'g', () => Key<string>());
            case 'b': return Pairs(new Dictionary<string, object?>(), 'h', () => Key<string>());
            case 'q': return Pairs(new Dictionary<int, object?>(), 'h', () => { Expect(':'); return Int(); });
            case 'M': return Pairs(new Dictionary<object, object?>(), 'h', () => Value() ?? throw Bad("null map key", at));
            case 'a': return Items('h', unfoldNulls: true);
            case 'l': return Items('h', unfoldNulls: false);
            default: throw Bad($"unsupported tag '{tag}'", at);
        }
    }

    /// <summary>Reads <c>key value</c> pairs up to <paramref name="end"/> into <paramref name="map"/>, registering it first so back-references to it resolve.</summary>
    private Dictionary<TKey, object?> Pairs<TKey>(Dictionary<TKey, object?> map, char end, Func<TKey> key)
        where TKey : notnull
    {
        objects.Add(map);
        while (Peek() != end)
        {
            TKey k = key();
            map[k] = Value();
        }

        pos++;
        return map;
    }

    /// <summary>Reads array or list items up to <paramref name="end"/>; in arrays <c>uN</c> stands for N nulls.</summary>
    private List<object?> Items(char end, bool unfoldNulls)
    {
        List<object?> items = [];
        objects.Add(items);
        while (Peek() != end)
        {
            if (unfoldNulls && Peek() == 'u')
            {
                pos++;
                items.AddRange(new object?[Int()]);
            }
            else
            {
                items.Add(Value());
            }
        }

        pos++;
        return items;
    }

    private T Key<T>() => Value() is T key ? key : throw Bad($"expected a {typeof(T).Name} key", pos);

    private T Cached<T>(List<T> cache, int index) =>
        index >= 0 && index < cache.Count ? cache[index] : throw Bad($"reference {index} is out of range", pos);

    private char Peek() => pos < text.Length ? text[pos] : throw Bad("unexpected end of data", pos);

    private char Next()
    {
        char c = Peek();
        pos++;
        return c;
    }

    private void Expect(char c)
    {
        if (Next() != c)
        {
            throw Bad($"expected '{c}'", pos - 1);
        }
    }

    private string Take(int length)
    {
        if (length < 0 || pos + length > text.Length)
        {
            throw Bad("unexpected end of data", pos);
        }

        pos += length;
        return text[(pos - length)..pos];
    }

    /// <summary>A length prefix, or a count: non-negative decimal digits.</summary>
    private int Count()
    {
        int start = pos;
        while (pos < text.Length && char.IsAsciiDigit(text[pos]))
        {
            pos++;
        }

        return pos > start && int.TryParse(text.AsSpan(start, pos - start), CultureInfo.InvariantCulture, out int n) ? n : throw Bad("expected a number", start);
    }

    private int Int()
    {
        int start = pos;
        if (pos < text.Length && text[pos] == '-')
        {
            pos++;
        }

        _ = Count();
        return int.Parse(text.AsSpan(start, pos - start), CultureInfo.InvariantCulture);
    }

    private double Float()
    {
        int start = pos;
        while (pos < text.Length && (char.IsAsciiDigit(text[pos]) || text[pos] is '+' or '-' or '.' or 'e' or 'E'))
        {
            pos++;
        }

        return double.TryParse(text.AsSpan(start, pos - start), CultureInfo.InvariantCulture, out double d) ? d : throw Bad("expected a float", start);
    }

    /// <summary>A URL-encoded string of <paramref name="length"/> characters after a separator.</summary>
    private string Decode(int length, char separator)
    {
        Expect(separator);
        return Uri.UnescapeDataString(Take(length));
    }
}
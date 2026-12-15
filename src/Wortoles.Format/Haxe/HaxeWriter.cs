using System.Globalization;
using System.Text;

namespace Wortoles.Format.Haxe;

/// <summary>Writes a dynamic tree as Haxe text serialization; the inverse of <see cref="HaxeReader"/>. Strings are cached (<c>R</c>) like Haxe does.</summary>
internal sealed class HaxeWriter
{
    private readonly StringBuilder sb = new();
    private readonly Dictionary<string, int> strings = [];

    private HaxeWriter()
    {
    }

    public static string Write(object? tree)
    {
        HaxeWriter w = new();
        w.Value(tree);
        return w.sb.ToString();
    }

    private void Value(object? v)
    {
        switch (v)
        {
            case null:
                sb.Append('n');
                break;
            case bool b:
                sb.Append(b ? 't' : 'f');
                break;
            case int i:
                sb.Append(i == 0 ? "z" : "i" + i.ToString(CultureInfo.InvariantCulture));
                break;
            case double d:
                sb.Append(double.IsNaN(d) ? "k" : double.IsNegativeInfinity(d) ? "m" : double.IsPositiveInfinity(d) ? "p" : "d" + d.ToString("R", CultureInfo.InvariantCulture));
                break;
            case string s:
                Text(s);
                break;
            case DateTime t:
                sb.Append('v').Append(t.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
                break;
            case Dictionary<string, object?> o:
                sb.Append('o');
                foreach ((string key, object? value) in o)
                {
                    Text(key);
                    Value(value);
                }

                sb.Append('g');
                break;
            case List<object?> a:
                Array(a);
                break;
            default:
                throw new NotSupportedException($"The Haxe writer does not handle {v.GetType().Name}.");
        }
    }

    private void Array(List<object?> items)
    {
        sb.Append('a');
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] is null)
            {
                int run = 1;
                while (i + run < items.Count && items[i + run] is null)
                {
                    run++;
                }

                sb.Append('u').Append(run.ToString(CultureInfo.InvariantCulture));
                i += run - 1;
            }
            else
            {
                Value(items[i]);
            }
        }

        sb.Append('h');
    }

    private void Text(string s)
    {
        if (strings.TryGetValue(s, out int index))
        {
            sb.Append('R').Append(index.ToString(CultureInfo.InvariantCulture));
            return;
        }

        strings[s] = strings.Count;
        string encoded = Uri.EscapeDataString(s);
        sb.Append('y').Append(encoded.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(encoded);
    }
}
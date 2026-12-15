using System.Text;

namespace Wortoles.Format.Hxbit;

/// <summary>Cursor over hxbit primitives.</summary>
public sealed class HxbitReader(byte[] b, int pos = 0)
{
    public byte[] Data => b;
    public int Pos { get; set; } = pos;

    public byte Peek() { Need(1); return b[Pos]; }
    public byte Byte() { Need(1); return b[Pos++]; }
    public void Skip(int n) { Need(n); Pos += n; }
    public int U16BE() { Need(2); int v = (b[Pos] << 8) | b[Pos + 1]; Pos += 2; return v; }

    public int Rint()
    {
        Need(1);
        if (b[Pos] != 0x80)
        {
            return b[Pos++];
        }

        Need(5);
        int v = BitConverter.ToInt32(b, Pos + 1);
        Pos += 5;
        return v;
    }

    /// <summary>Length is stored +1; 0 = null. Invalid UTF-8 round-trips poorly, use Latin-1 offsets if exact text matters.</summary>
    public string? Str()
    {
        int n = Rint();
        if (n == 0)
        {
            return null;
        }

        Need(n - 1);
        string s = Encoding.UTF8.GetString(b, Pos, n - 1);
        Pos += n - 1;
        return s;
    }

    private void Need(int n)
    {
        if (n < 0 || Pos + n > b.Length)
        {
            throw new InvalidDataException($"Unexpected end of body at {Pos}");
        }
    }
}
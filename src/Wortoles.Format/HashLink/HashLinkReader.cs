namespace Wortoles.Format.HashLink;

/// <summary>Cursor over HashLink bytecode. Past the end, numbers read as 0.</summary>
public ref struct HashLinkReader(ReadOnlySpan<byte> code, int position)
{
    private readonly ReadOnlySpan<byte> code = code;

    public int Position { get; private set; } = position;

    /// <summary>HashLink's packed integer: 1, 2 or 4 bytes, by the top two bits; the third is the sign.</summary>
    public int Index()
    {
        int first = Byte();
        if ((first & 0x80) == 0)
        {
            return first;
        }

        int value = first & 0x1F;
        for (int more = (first & 0x40) == 0 ? 1 : 3; more > 0; more--)
        {
            value = (value << 8) | Byte();
        }

        return (first & 0x20) == 0 ? value : -value;
    }

    /// <summary>The next <paramref name="count"/> bytes; throws when the file ends before.</summary>
    public ReadOnlySpan<byte> Take(long count)
    {
        if (count < 0 || count > code.Length - Position)
        {
            throw new InvalidDataException("A table ends outside the file.");
        }

        ReadOnlySpan<byte> taken = code.Slice(Position, (int)count);
        Position += (int)count;
        return taken;
    }

    /// <summary>Reads an instruction with two operands; false when it is not <paramref name="op"/>.</summary>
    public bool Op(HashLinkOp op, out int a, out int b)
    {
        bool same = Byte() == (int)op;
        a = Index();
        b = Index();
        return same;
    }

    /// <summary>Reads an instruction with three operands; false when it is not <paramref name="op"/>.</summary>
    public bool Op(HashLinkOp op, out int a, out int b, out int c)
    {
        bool same = Op(op, out a, out b);
        c = Index();
        return same;
    }

    /// <summary>Reads <c>result = function(a, b)</c>; false when the instruction is another.</summary>
    public bool Call2(out int result, out int function, out int a, out int b)
    {
        bool same = Op(HashLinkOp.Call2, out result, out function, out a);
        b = Index();
        return same;
    }

    private int Byte() => Position < code.Length ? code[Position++] : 0;
}
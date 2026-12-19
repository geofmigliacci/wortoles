using System.Text;

using Wortoles.Format.Hxbit;

namespace Wortoles.Format.Edits;

/// <summary>One byte-range replacement in the hxbit body.</summary>
public sealed record Splice(int Offset, int OldLength, byte[] NewBytes);

public sealed class EditPlan
{
    private readonly List<Splice> edits = [];
    public IReadOnlyList<Splice> Edits => edits;

    /// <summary>hxbit varint: 0..127 as one byte, otherwise 0x80 + int32 LE.</summary>
    public static byte[] WInt(int v) => v is >= 0 and < 0x80 ? [(byte)v] : [0x80, .. BitConverter.GetBytes(v)];

    /// <summary>hxbit string: varint(length + 1) then UTF-8 bytes.</summary>
    public static byte[] WStr(string v)
    {
        byte[] b = Encoding.UTF8.GetBytes(v);
        return [.. WInt(b.Length + 1), .. b];
    }

    /// <summary>hxbit array: varint(count + 1) then the items.</summary>
    public static byte[] WList(IReadOnlyCollection<byte[]> items) => [.. WInt(items.Count + 1), .. items.SelectMany(i => i)];

    /// <summary>hxbit array of strings.</summary>
    public static byte[] WStrings(IEnumerable<string> values) => WList([.. values.Select(WStr)]);

    /// <summary>Rewrites one field, dropping any smaller edit already queued inside it.</summary>
    public void Set(FieldSpan field, byte[] bytes) => Replace(field.Start, field.End - field.Start, bytes);

    /// <summary>Replace the int in one field. Last edit on the same range wins.</summary>
    public void SetInt(FieldSpan field, int value) => Add(new Splice(field.Start, field.End - field.Start, WInt(value)));

    public void Add(Splice s)
    {
        edits.RemoveAll(e => e.Offset == s.Offset && e.OldLength == s.OldLength);
        edits.Add(s);
    }

    public byte[] Apply(byte[] body)
    {
        List<Splice> sorted = edits.OrderBy(e => e.Offset).ThenBy(e => e.OldLength).ToList();
        for (int i = 1; i < sorted.Count; i++)
        {
            if (sorted[i].Offset < sorted[i - 1].Offset + sorted[i - 1].OldLength)
            {
                throw new InvalidOperationException($"Overlapping edits at {sorted[i].Offset}.");
            }
        }

        using MemoryStream ms = new MemoryStream(body.Length + 64);
        int pos = 0;
        foreach (Splice? e in sorted)
        {
            if (e.Offset + e.OldLength > body.Length)
            {
                throw new InvalidOperationException("Edit beyond end of body.");
            }

            ms.Write(body, pos, e.Offset - pos);
            ms.Write(e.NewBytes);
            pos = e.Offset + e.OldLength;
        }
        ms.Write(body, pos, body.Length - pos);
        return ms.ToArray();
    }

    /// <summary>Position in the new body of an old offset that is not inside an edit.</summary>
    public int Shift(int oldOffset) =>
        oldOffset + edits.Where(e => e.Offset + e.OldLength <= oldOffset).Sum(e => e.NewBytes.Length - e.OldLength);

    /// <summary>Replace a byte range, dropping any smaller edit already queued inside it. What is inserted just before the range stays.</summary>
    public void Replace(int offset, int oldLength, byte[] newBytes)
    {
        edits.RemoveAll(e => e.Offset >= offset && e.Offset + e.OldLength <= offset + oldLength && (e.Offset > offset || e.OldLength > 0));
        edits.Add(new Splice(offset, oldLength, newBytes));
    }
}
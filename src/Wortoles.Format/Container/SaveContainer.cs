using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.IO.Compression;
using System.Security.Cryptography;

namespace Wortoles.Format.Container;

/// <summary>A parsed WTA5 save: ciphered header/signature/zlib body sections.</summary>
public sealed class SaveFile
{
    public byte[] Header { get; init; } = [];
    public byte[] Body { get; set; } = [];
    public bool SignatureOk { get; init; }
    /// <summary>False when the body section holds raw hxbit (some saves are stored uncompressed).</summary>
    public bool Compressed { get; init; } = true;
    /// <summary>Bytes after the 3 sections, kept verbatim.</summary>
    public byte[] Tail { get; init; } = [];
    /// <summary>Bytes after the end of the zlib stream inside section 2, kept verbatim.</summary>
    public byte[] ZlibTail { get; init; } = [];
}

public interface ISaveContainer
{
    SaveFile Read(byte[] data);
    byte[] Write(SaveFile save);
}

public sealed class SaveContainer : ISaveContainer
{
    private const uint Key = 0xCAFECAFE;

    private static readonly byte[] Magic = "WTA5"u8.ToArray();

    /// <summary>Symmetric: XOR each 4-byte word with its offset in the section and the key.</summary>
    public static byte[] Crypt(ReadOnlySpan<byte> src)
    {
        byte[] b = src.ToArray();
        for (int o = 0; o + 4 <= b.Length; o += 4)
        {
            uint w = BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(o));
            BinaryPrimitives.WriteUInt32LittleEndian(b.AsSpan(o), w ^ (uint)o ^ Key);
        }
        return b;
    }

    [SuppressMessage("Security", "CA5350", Justification = "SHA1 is mandated by the Wartales save format, not used for security.")]
    public static byte[] Signature(ReadOnlySpan<byte> body)
    {
        byte[] h = SHA1.HashData(body);
        byte[] sig = new byte[20];
        for (int i = 0; i < 20; i++)
        {
            sig[i] = i + 8 < 20 ? (byte)(h[i] ^ h[i + 8]) : h[i];
        }

        return sig;
    }

    public SaveFile Read(byte[] data)
    {
        if (data.Length < 4 || !data.AsSpan(0, 4).SequenceEqual(Magic))
        {
            throw new InvalidDataException("Not a WTA5 save.");
        }

        int pos = 4;
        byte[][] sections = new byte[3][];
        for (int i = 0; i < 3; i++)
        {
            if (pos + 4 > data.Length)
            {
                throw new InvalidDataException("Truncated save.");
            }

            int len = checked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(pos)));
            pos += 4;
            if (len < 0 || pos + len > data.Length)
            {
                throw new InvalidDataException("Truncated save.");
            }

            sections[i] = data.AsSpan(pos, len).ToArray();
            pos += len;
        }

        byte[] raw = Crypt(sections[2]);
        bool compressed = raw.Length >= 2 && raw[0] == 0x78; // zlib CMF; raw hxbit starts with 0x04 "HXS"
        (byte[]? body, byte[]? zlibTail) = compressed ? Inflate(raw) : (raw, []);
        return new SaveFile
        {
            Header = Crypt(sections[0]),
            Body = body,
            ZlibTail = zlibTail,
            Compressed = compressed,
            Tail = data.AsSpan(pos).ToArray(),
            SignatureOk = Signature(body).AsSpan().SequenceEqual(Crypt(sections[1])),
        };
    }

    public byte[] Write(SaveFile save)
    {
        using MemoryStream comp = new MemoryStream();
        if (save.Compressed)
        {
            using (ZLibStream z = new ZLibStream(comp, CompressionLevel.SmallestSize, leaveOpen: true))
            {
                z.Write(save.Body);
            }

            comp.Write(save.ZlibTail);
        }
        else
        {
            comp.Write(save.Body);
        }

        using MemoryStream o = new MemoryStream();
        o.Write(Magic);
        Span<byte> len = stackalloc byte[4];
        foreach (byte[]? part in new[] { Crypt(save.Header), Crypt(Signature(save.Body)), Crypt(comp.ToArray()) })
        {
            BinaryPrimitives.WriteUInt32LittleEndian(len, (uint)part.Length);
            o.Write(len);
            o.Write(part);
        }
        o.Write(save.Tail);
        return o.ToArray();
    }

    /// <summary>Inflate a zlib stream and return any bytes following it.</summary>
    private static (byte[] body, byte[] tail) Inflate(byte[] z)
    {
        using MemoryStream src = new MemoryStream(z);
        using ZLibStream zs = new ZLibStream(src, CompressionMode.Decompress);
        using MemoryStream outMs = new MemoryStream();
        zs.CopyTo(outMs);
        return (outMs.ToArray(), []);
    }
}
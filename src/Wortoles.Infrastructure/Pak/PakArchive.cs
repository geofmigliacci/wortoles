using System.Text;

namespace Wortoles.Infrastructure.Pak;

/// <summary>
/// Read-only view of a Heaps <c>.pak</c> archive: <c>PAK</c> + version byte, u32 header size, u32 data size, then a
/// directory tree. Entry: name length, name, flags (bit 0 folder, bit 1 wide offset); folder = u32 child count; file =
/// offset (u32, or f64 when flags bit 1 is set), u32 size, u32 crc. Data offsets are relative to the header size.
/// Only the directory is kept in memory; file bytes are read on demand.
/// </summary>
public sealed class PakArchive : IPakArchive
{
    private readonly string path;
    private readonly long dataStart;
    private readonly Dictionary<string, (long Offset, int Size)> entries = new(StringComparer.Ordinal);

    public PakArchive(string path)
    {
        this.path = path;
        using FileStream f = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        byte[] head = new byte[12];
        f.ReadExactly(head);
        if (head[0] != (byte)'P' || head[1] != (byte)'A' || head[2] != (byte)'K')
        {
            throw new InvalidDataException($"{path} is not a PAK archive.");
        }

        int headerSize = BitConverter.ToInt32(head, 4);
        dataStart = headerSize;
        byte[] dir = new byte[headerSize - 12];
        f.ReadExactly(dir);
        ParseDirectory(dir);
    }

    public IReadOnlyCollection<string> Files => entries.Keys;

    public bool Contains(string name) => entries.ContainsKey(name);

    public byte[] Read(string name)
    {
        if (!entries.TryGetValue(name, out (long Offset, int Size) e))
        {
            throw new FileNotFoundException($"{name} not in {Path.GetFileName(path)}.");
        }

        using FileStream f = new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        f.Seek(dataStart + e.Offset, SeekOrigin.Begin);
        byte[] buf = new byte[e.Size];
        f.ReadExactly(buf);
        return buf;
    }

    private void ParseDirectory(byte[] d)
    {
        int pos = 0;
        int nameLen = d[pos++];
        pos += nameLen; // root name, normally empty
        if ((d[pos++] & 1) == 0)
        {
            throw new InvalidDataException("PAK root is not a folder.");
        }

        Stack<(string Prefix, int Left)> stack = new();
        stack.Push((string.Empty, BitConverter.ToInt32(d, pos)));
        pos += 4;
        while (stack.Count > 0)
        {
            (string prefix, int left) = stack.Pop();
            if (left == 0)
            {
                continue;
            }

            stack.Push((prefix, left - 1));
            int n = d[pos++];
            string name = Encoding.UTF8.GetString(d, pos, n);
            pos += n;
            int flags = d[pos++];
            if ((flags & 1) != 0)
            {
                stack.Push((prefix + name + "/", BitConverter.ToInt32(d, pos)));
                pos += 4;
                continue;
            }

            long offset;
            if ((flags & 2) != 0)
            {
                offset = (long)BitConverter.ToDouble(d, pos);
                pos += 8;
            }
            else
            {
                offset = BitConverter.ToUInt32(d, pos);
                pos += 4;
            }

            int size = BitConverter.ToInt32(d, pos);
            pos += 8; // size + crc
            entries[prefix + name] = (offset, size);
        }
    }
}
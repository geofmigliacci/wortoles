using System.Text;

namespace Wortoles.Infrastructure.Tests;

/// <summary>Builds a minimal Heaps <c>.pak</c> so the reader can be tested without the game.</summary>
internal static class TestPak
{
    public static void Write(string path, params (string Name, byte[] Data)[] files)
    {
        using MemoryStream dir = new();
        using BinaryWriter d = new(dir);
        d.Write((byte)0); // root name
        d.Write((byte)1); // folder
        d.Write(files.Length);
        int offset = 0;
        foreach ((string name, byte[] data) in files)
        {
            byte[] n = Encoding.UTF8.GetBytes(name);
            d.Write((byte)n.Length);
            d.Write(n);
            d.Write((byte)0); // file, narrow offset
            d.Write(offset);
            d.Write(data.Length);
            d.Write(0); // crc
            offset += data.Length;
        }

        using FileStream f = File.Create(path);
        using BinaryWriter w = new(f);
        w.Write("PAK"u8);
        w.Write((byte)1);
        w.Write(12 + (int)dir.Length);
        w.Write(offset);
        w.Write(dir.ToArray());
        foreach ((_, byte[] data) in files)
        {
            w.Write(data);
        }
    }
}
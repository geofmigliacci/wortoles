using System.Text;

namespace Wortoles.Infrastructure.Tests;

/// <summary>Writes small DDS textures the way the game's are: the real ones are not ours to commit.</summary>
internal static class FakeTexture
{
    public const ushort Red = 0xf800; // 5 bits of red, 6 of green, 5 of blue
    public const ushort Green = 0x07e0;
    public const ushort Blue = 0x001f;
    public const ushort White = 0xffff;

    /// <summary>A 4x4 texture of one colour.</summary>
    public static byte[] Plain(ushort color) => Create("DXT1", 4, 4, 1, ColorBlock(color, 0));

    public static byte[] Create(string format, int width, int height, int sizes, params byte[][] blocks)
    {
        byte[] header = new byte[128];
        "DDS "u8.CopyTo(header);
        BitConverter.GetBytes(height).CopyTo(header, 12);
        BitConverter.GetBytes(width).CopyTo(header, 16);
        BitConverter.GetBytes(sizes).CopyTo(header, 28);
        Encoding.ASCII.GetBytes(format).CopyTo(header, 84);
        return [.. header, .. blocks.SelectMany(b => b)];
    }

    /// <summary>4x4 pixels between two colours; each pixel picks one of four in <paramref name="picks"/>, the first in the lowest two bits.</summary>
    public static byte[] ColorBlock(ushort first, ushort second, uint picks = 0) => [.. BitConverter.GetBytes(first), .. BitConverter.GetBytes(second), .. BitConverter.GetBytes(picks)];
}
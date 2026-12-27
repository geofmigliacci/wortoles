using System.Buffers.Binary;

namespace Wortoles.Format.Models;

/// <summary>A DirectDraw texture compressed as DXT1 or DXT5, which the game keeps under the <c>.png</c> name of its source.</summary>
public sealed class DdsImage
{
    private const int HeaderSize = 128;
    private readonly byte[] rgba;

    private DdsImage(int width, int height)
    {
        Width = width;
        Height = height;
        rgba = new byte[width * height * 4];
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>Four bytes for each pixel, the top row first: red, green, blue, alpha.</summary>
    public ReadOnlySpan<byte> Rgba => rgba;

    /// <summary>Decodes the largest of the texture's sizes that is no wider than <paramref name="maxWidth"/>, or the smallest it has.</summary>
    public static DdsImage Read(ReadOnlySpan<byte> file, int maxWidth)
    {
        if (file.Length < HeaderSize || !file[..4].SequenceEqual("DDS "u8))
        {
            throw new InvalidDataException("Not a DDS texture.");
        }

        ReadOnlySpan<byte> format = file[84..88];
        bool alphaBlocks = format.SequenceEqual("DXT5"u8);
        if (!alphaBlocks && !format.SequenceEqual("DXT1"u8))
        {
            throw new InvalidDataException("The texture is compressed in an unknown way.");
        }

        int blockSize = alphaBlocks ? 16 : 8;
        int height = BinaryPrimitives.ReadInt32LittleEndian(file[12..]);
        int width = BinaryPrimitives.ReadInt32LittleEndian(file[16..]);
        int smaller = BinaryPrimitives.ReadInt32LittleEndian(file[28..]) - 1;
        int at = HeaderSize;
        for (; width > maxWidth && smaller > 0; smaller--)
        {
            at += (width + 3) / 4 * ((height + 3) / 4) * blockSize;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }

        DdsImage image = new(width, height);
        for (int y = 0; y < height; y += 4)
        {
            for (int x = 0; x < width; x += 4)
            {
                image.Colors(file.Slice(at + blockSize - 8, 8), x, y, alphaBlocks);
                if (alphaBlocks)
                {
                    image.Alphas(file.Slice(at, 8), x, y);
                }

                at += blockSize;
            }
        }

        return image;
    }

    /// <summary>This picture with <paramref name="top"/> laid over it, as much as <paramref name="strength"/> is red. All three have the same size.</summary>
    public DdsImage Under(DdsImage top, DdsImage strength)
    {
        if ((top.Width, top.Height) != (Width, Height) || (strength.Width, strength.Height) != (Width, Height))
        {
            throw new InvalidDataException("The textures have different sizes.");
        }

        DdsImage mix = new(Width, Height);
        for (int i = 0; i < rgba.Length; i++)
        {
            mix.rgba[i] = i % 4 == 3 ? rgba[i] : (byte)(rgba[i] + ((top.rgba[i] - rgba[i]) * strength.rgba[i - (i % 4)] / 255));
        }

        return mix;
    }

    /// <summary>Two colours of 16 bits, then two bits for each pixel: one of the two or a mix. In DXT1 their order says whether the last value is a hole.</summary>
    private void Colors(ReadOnlySpan<byte> block, int left, int top, bool alphaBlocks)
    {
        int a = BinaryPrimitives.ReadUInt16LittleEndian(block);
        int b = BinaryPrimitives.ReadUInt16LittleEndian(block[2..]);
        uint picks = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
        bool four = alphaBlocks || a > b;
        Span<byte> colors = stackalloc byte[16];
        for (int c = 0; c < 3; c++)
        {
            int first = Channel(a, c);
            int second = Channel(b, c);
            colors[c] = (byte)first;
            colors[4 + c] = (byte)second;
            colors[8 + c] = (byte)(four ? ((2 * first) + second) / 3 : (first + second) / 2);
            colors[12 + c] = (byte)(four ? (first + (2 * second)) / 3 : 0);
        }

        colors[3] = colors[7] = colors[11] = 255;
        colors[15] = (byte)(four ? 255 : 0);
        for (int i = 0; i < 16; i++, picks >>= 2)
        {
            if (Offset(left, top, i) is { } at)
            {
                colors.Slice((int)(picks & 3) * 4, 4).CopyTo(rgba.AsSpan(at));
            }
        }
    }

    /// <summary>Two alphas, then three bits for each pixel: one of the two or a mix.</summary>
    private void Alphas(ReadOnlySpan<byte> block, int left, int top)
    {
        int a = block[0];
        int b = block[1];
        ulong picks = BinaryPrimitives.ReadUInt64LittleEndian(block) >> 16;
        for (int i = 0; i < 16; i++, picks >>= 3)
        {
            int pick = (int)(picks & 7);
            int alpha = pick switch
            {
                0 => a,
                1 => b,
                _ when a > b => (((8 - pick) * a) + ((pick - 1) * b)) / 7,
                6 => 0,
                7 => 255,
                _ => (((6 - pick) * a) + ((pick - 1) * b)) / 5,
            };
            if (Offset(left, top, i) is { } at)
            {
                rgba[at + 3] = (byte)alpha;
            }
        }
    }

    /// <summary>One channel of a colour stored as 5 bits of red, 6 of green and 5 of blue.</summary>
    private static int Channel(int color, int channel) => channel switch
    {
        0 => (color >> 11) * 255 / 31,
        1 => ((color >> 5) & 63) * 255 / 63,
        _ => (color & 31) * 255 / 31,
    };

    /// <summary>Where a pixel of a 4x4 block goes; null past the edge of a texture smaller than the block.</summary>
    private int? Offset(int left, int top, int i)
    {
        int x = left + (i % 4);
        int y = top + (i / 4);
        return x < Width && y < Height ? ((y * Width) + x) * 4 : null;
    }
}
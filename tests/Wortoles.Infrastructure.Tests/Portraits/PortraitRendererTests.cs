using System.Text;

using Silk.NET.Core.Native;

using Wortoles.Domain.Units;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Portraits;

namespace Wortoles.Infrastructure.Tests.Portraits;

/// <summary>Draws a head made of one triangle, from files written here the way the game's are: the real ones are not ours to commit.</summary>
public class PortraitRendererTests
{
    private const int Size = 40;
    private static readonly Look Bald = new(false, 0, Look.Bald, Look.Shaven, 0, 0, unchecked((int)0xff800000), 0, unchecked((int)0xff0000ff), 0);

    /// <summary>Windows' own Direct3D without a card stands for the graphics card.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void Draw_TintsTheSkin_AndLaysTheTattooOnIt(bool gpu)
    {
        if (gpu && !OperatingSystem.IsWindows())
        {
            return; // no Direct3D there
        }

        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        game.ReadAtlas("chars/Basemesh/ModelFace1.fbx").Returns(Triangle("Mat_BasemeshFace1_M", "skin.png"));
        game.ReadAtlas("skin.png").Returns(White());
        game.ReadAtlas("chars/Face/Tattoo/Tattoo2_M.png").Returns(White());
        Exception? failure = null;
        using PortraitRenderer renderer = new(game, e => failure = e) { Driver = gpu ? D3DDriverType.Warp : null };

        byte[] plain = renderer.Draw(Bald, 0, Size)!;
        byte[] tattooed = renderer.Draw(Bald with { Tattoo = 2 }, 0, Size)!;

        plain[..4].Should().Equal([0, 0, 0, 0], "the corner is not covered");
        Middle(plain).Should().Match<byte[]>(p => p[0] == 0 && p[2] > 120 && p[3] == 255, "the skin is dark red, in blue, green, red, alpha");
        Middle(tattooed).Should().Match<byte[]>(p => p[0] > 200 && p[2] == 0, "the tattoo is blue");
        Middle(renderer.Draw(Bald, 90, Size)!).Should().Equal([0, 0, 0, 0], "it is flat, so nothing shows from the side");
        game.Received(1).ReadAtlas("skin.png");
        failure.Should().BeNull();
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Draw_AWarHorse_LaysThePatternOnItsCoat(bool gpu)
    {
        if (gpu && !OperatingSystem.IsWindows())
        {
            return; // no Direct3D there
        }

        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        game.ReadAtlas("chars/WarHorse/Model.fbx").Returns(Triangle("Mat_WarHorse", "unused.png"));
        game.ReadAtlas("chars/WarHorse/WarHorse3_Albedo_1K.png").Returns(Plain(0xf800)); // red, in 5, 6 and 5 bits
        game.ReadAtlas("chars/WarHorse/WarHorse4_Albedo_1K.png").Returns(Plain(0x001f)); // blue
        game.ReadAtlas("chars/WarHorse/WarHorse_PintoMask2_1K.png").Returns(White());
        using PortraitRenderer renderer = new(game) { Driver = gpu ? D3DDriverType.Warp : null };

        Middle(renderer.Draw(new HorseLook(false, 3), 0, Size)!).Should().Match<byte[]>(p => p[0] == 0 && p[2] > 90 && p[3] == 255, "the coat is red");
        Middle(renderer.Draw(new HorseLook(false, 3, 2, 4), 0, Size)!).Should().Match<byte[]>(p => p[0] > 90 && p[2] == 0, "the pattern covers it in blue");
        renderer.Draw(new HorseLook(true, 1), 0, Size).Should().BeNull("a pony has a model of its own");
    }

    [Fact]
    public void Draw_WithoutAGraphicsCard_SaysSoOnce_AndDrawsAnyway()
    {
        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        game.ReadAtlas("chars/Basemesh/ModelFace1.fbx").Returns(Triangle("Mat_BasemeshFace1_M", "skin.png"));
        game.ReadAtlas("skin.png").Returns(White());
        int failures = 0;
        using PortraitRenderer renderer = new(game, _ => failures++) { Driver = D3DDriverType.Unknown }; // refused by Direct3D

        Middle(renderer.Draw(Bald, 0, Size)!)[3].Should().Be(255);
        Middle(renderer.Draw(Bald, 10, Size)!)[3].Should().Be(255);
        failures.Should().Be(1);
    }

    [Fact]
    public void Draw_WithoutTheGame_OrWithAnUnknownModel()
    {
        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        using PortraitRenderer renderer = new(game);
        renderer.Draw(Bald, 0, Size).Should().BeNull();

        game.ReadAtlas(Arg.Any<string>()).Returns("HMD\u0007 another version"u8.ToArray());
        renderer.Invoking(r => r.Draw(Bald, 0, Size)).Should().Throw<InvalidDataException>();
    }

    private static byte[] Middle(byte[] picture) => picture[(((Size / 2 * Size) + (Size / 2)) * 4)..][..4];

    /// <summary>A 4x4 DXT1 texture of one colour.</summary>
    private static byte[] White() => Plain(0xffff);

    private static byte[] Plain(ushort color)
    {
        byte[] file = new byte[136];
        "DDS "u8.CopyTo(file);
        file[12] = file[16] = 4;
        file[28] = 1;
        "DXT1"u8.CopyTo(file.AsSpan(84));
        BitConverter.GetBytes(color).CopyTo(file, 128); // the first colour; every pixel picks it
        return file;
    }

    /// <summary>A triangle facing the viewer around the place where the head's middle is, on a joint at the origin.</summary>
    private static byte[] Triangle(string material, string texture)
    {
        using MemoryStream file = new();
        using BinaryWriter w = new(file);
        void Name(string? name)
        {
            w.Write((byte)(name is null ? 255 : name.Length));
            w.Write(Encoding.UTF8.GetBytes(name ?? string.Empty));
        }

        void Floats(params float[] values) => values.ToList().ForEach(w.Write);

        w.Write("HMD\u0006"u8);
        w.Write(0); // where the data starts, filled below
        w.Write((byte)0);
        w.Write(1); // geometries
        w.Write((byte)0);
        w.Write(3);
        w.Write((byte)11);
        w.Write((byte)4);
        foreach (string input in new[] { "position", "normal", "tangent", "uv" })
        {
            Name(input);
            w.Write((byte)3);
        }

        w.Write(0);
        w.Write((byte)1);
        w.Write(3);
        w.Write(3 * 11 * 4);
        Floats(new float[6]);
        w.Write(1); // materials
        w.Write((byte)0);
        Name(material);
        Name(texture);
        w.Write((short)0);
        Floats(0);
        w.Write(1); // models
        w.Write((byte)0);
        Name("Head");
        w.Write(0);
        Name(null);
        Floats(0, 0, 0, 0, 0, 0, 1, 1, 1);
        w.Write(1);
        w.Write((byte)1);
        w.Write(0);
        Name("Skin");
        w.Write((byte)0);
        w.Write((ushort)1); // joints
        w.Write((byte)0);
        Name("JNT_HeadJ");
        w.Write((ushort)0);
        Floats(new float[6]);
        w.Write((ushort)1);
        Floats(new float[6]);
        w.Write((byte)0);
        int data = (int)file.Position;
        foreach ((float x, float y) in new[] { (-0.1f, 0f), (0.1f, 0f), (0f, 0.2f) })
        {
            Floats(x, y, 0, 0, 0, 1, 0, 0, 0, 0.5f, 0.5f);
        }

        new ushort[] { 0, 1, 2 }.ToList().ForEach(w.Write);
        file.Position = 4;
        w.Write(data);
        return file.ToArray();
    }
}
using System.Numerics;

using Silk.NET.Core.Native;

using Wortoles.Domain.Units;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Portraits;

namespace Wortoles.Infrastructure.Tests.Portraits;

/// <summary>Draws a head made of one triangle (<see cref="FakeModel"/>).</summary>
public class PortraitRendererTests
{
    private const int Size = 40;
    private static readonly string[] Channels = ["blue", "green", "red"];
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
        game.ReadAtlas("chars/Basemesh/ModelFace1.fbx").Returns(FakeModel.Triangle("Mat_BasemeshFace1_M", "skin.png"));
        game.ReadAtlas("skin.png").Returns(FakeTexture.Plain(FakeTexture.White));
        game.ReadAtlas("chars/Face/Tattoo/Tattoo2_M.png").Returns(FakeTexture.Plain(FakeTexture.White));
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
        game.ReadAtlas("chars/WarHorse/Model.fbx").Returns(FakeModel.Triangle("Mat_WarHorse", "unused.png"));
        game.ReadAtlas("chars/WarHorse/WarHorse3_Albedo_1K.png").Returns(FakeTexture.Plain(FakeTexture.Red));
        game.ReadAtlas("chars/WarHorse/WarHorse4_Albedo_1K.png").Returns(FakeTexture.Plain(FakeTexture.Blue));
        game.ReadAtlas("chars/WarHorse/WarHorse_PintoMask2_1K.png").Returns(FakeTexture.Plain(FakeTexture.White));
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
        game.ReadAtlas("chars/Basemesh/ModelFace1.fbx").Returns(FakeModel.Triangle("Mat_BasemeshFace1_M", "skin.png"));
        game.ReadAtlas("skin.png").Returns(FakeTexture.Plain(FakeTexture.White));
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

    /// <summary>Hair and beard are models of their own: they must land on the head, whatever way they are stored.</summary>
    [Theory, InlineData(false), InlineData(true)]
    public void Draw_PutsHairAndBeardOnTheHead(bool gpu)
    {
        if (gpu && !OperatingSystem.IsWindows())
        {
            return; // no Direct3D there
        }

        const int Green = unchecked((int)0xff00ff00);
        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        game.ReadAtlas("chars/Basemesh/ModelFace1.fbx").Returns(FakeModel.Triangle("Mat_BasemeshFace1_M", "white.png"));
        game.ReadAtlas("white.png").Returns(FakeTexture.Plain(FakeTexture.White));
        game.ReadAtlas("hole.png").Returns(FakeTexture.Create("DXT1", 4, 4, 1, FakeTexture.ColorBlock(0, FakeTexture.White, uint.MaxValue)));
        // A hair model lies on its back, facing the side; each stands a little before the face
        static Vector3 Lying(Vector3 v) => new(v.Z + 0.05f, v.X, v.Y);
        game.ReadAtlas("chars/Hair/Hair1.fbx").Returns(FakeModel.Triangle("Mat_Hair", "white.png", move: Lying));
        game.ReadAtlas("chars/Hair/Hair2.fbx").Returns(FakeModel.Triangle("Mat_Hair", "hole.png", move: Lying));
        // A beard's skeleton can stand elsewhere: its head joint tells where
        Vector3 away = new(0, 5, 0);
        game.ReadAtlas("chars/Hair/Beard1.fbx").Returns(FakeModel.Triangle("Mat_Beard", "white.png", away, v => v + away + new Vector3(0, 0, 0.05f)));
        game.ReadAtlas("chars/Hair/Beard2.fbx").Returns(FakeModel.Triangle("Mat_Jewelry", "white.png", away, v => v + away + new Vector3(0, 0, 0.05f)));
        using PortraitRenderer renderer = new(game) { Driver = gpu ? D3DDriverType.Warp : null };
        Look look = Bald with { HairColor = Green };
        byte[] skin = Middle(renderer.Draw(look, 0, Size)!);

        Middle(renderer.Draw(look with { Hair = 0 }, 0, Size)!).Should().Match<byte[]>(p => p[1] > 120 && p[2] == 0, "the hair covers the face");
        Middle(renderer.Draw(look with { Hair = 1 }, 0, Size)!).Should().Equal(skin, "the face shows through the holes of the hair");
        Middle(renderer.Draw(look with { Beard = 0 }, 0, Size)!).Should().Match<byte[]>(p => p[1] > 120 && p[2] == 0, "the beard has the colour of the hair");
        Middle(renderer.Draw(look with { Beard = 1 }, 0, Size)!).Should().Match<byte[]>(p => p[0] > 120 && p[1] == p[0] && p[2] == p[0], "its jewels are not dyed");
        Middle(renderer.Draw(look with { Hair = 9, Beard = 9 }, 0, Size)!).Should().Equal(skin, "a missing model leaves the rest");
    }

    [Fact]
    public void Draw_AWoman_WithHerOwnFiles_AndTheWarPaintOverTheTattoo()
    {
        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        game.ReadAtlas("chars/Basemesh/ModelFace1W.fbx").Returns(FakeModel.Triangle("Mat_BasemeshFace1_W", "white.png"));
        foreach (string file in new[] { "white.png", "chars/Face/Tattoo/Tattoo2_W.png", "chars/Face/Warpaint/3_W.png" })
        {
            game.ReadAtlas(file).Returns(FakeTexture.Plain(FakeTexture.White));
        }

        using PortraitRenderer renderer = new(game) { Driver = null };
        Look woman = Bald with { Woman = true, Beard = Look.WomansBeard, Tattoo = 2, WarPaintColor = unchecked((int)0xff00ff00) };

        Middle(renderer.Draw(woman, 0, Size)!).Should().Match<byte[]>(p => p[0] > 200 && p[1] == 0, "the tattoo is blue");
        Middle(renderer.Draw(woman with { WarPaint = 3 }, 0, Size)!).Should().Match<byte[]>(p => p[0] == 0 && p[1] > 200, "the war paint is green");
    }

    [Fact]
    public void Draw_AHorse_WithItsMarks_ItsManeAndItsHarness()
    {
        IGameData game = Substitute.For<IGameData>();
        game.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        using PortraitRenderer renderer = new(game) { Driver = null };
        void Files(string model, string material, params (string Name, ushort Color)[] textures)
        {
            game.ReadAtlas(model).Returns(FakeModel.Triangle(material, "harness.png"));
            foreach ((string name, ushort color) in textures)
            {
                game.ReadAtlas(name).Returns(FakeTexture.Plain(color));
            }
        }

        const string Folder = "chars/WarHorse/WarHorse";
        Files("chars/WarHorse/Model.fbx", "Mat_WarHorse", (Folder + "3_Albedo_1K.png", FakeTexture.Red), (Folder + "1_Albedo_1K.png", FakeTexture.Blue), (Folder + "_FaceMark2_1K.png", FakeTexture.White), (Folder + "_LegsMark4_1K.png", FakeTexture.White));
        Shown(new HorseLook(false, 3)).Should().Be("red");
        Shown(new HorseLook(false, 3, FaceMark: 2)).Should().Be("blue", "a mark shows the first coat");
        Shown(new HorseLook(false, 3, LegMark: 4)).Should().Be("blue");
        Shown(new HorseLook(false, 3, FaceMark: 5)).Should().Be("red", "the picture of this mark is missing");
        renderer.Draw(new HorseLook(false, 7), 0, Size).Should().BeNull("the picture of this coat is missing");

        Files("chars/Horse/Model.fbx", "Mat_Horse1", ("chars/Horse/Horse02_Albedo_1K.png", FakeTexture.Green), ("chars/Horse/Horse02_Fur_Albedo_1K.png", FakeTexture.Blue), ("chars/Horse/Horse03_Fur_Albedo_1K.png", FakeTexture.Red), ("harness.png", FakeTexture.Red));
        Shown(new HorseLook(true, 2)).Should().Be("green");

        foreach ((string material, string color) in new[] { ("Mat_Horse_Fur1", "blue"), ("Mat_Saddle", "red") })
        {
            IGameData other = Substitute.For<IGameData>();
            other.ReadAtlas(Arg.Any<string>()).Returns(c => game.ReadAtlas(c.Arg<string>()));
            other.ReadAtlas("chars/Horse/Model.fbx").Returns(FakeModel.Triangle(material, "harness.png"));
            using PortraitRenderer second = new(other) { Driver = null };
            Name(Middle(second.Draw(new HorseLook(true, 2), 0, Size)!)).Should().Be(color, material);
        }

        string Shown(HorseLook look) => Name(Middle(renderer.Draw(look, 0, Size)!));
    }

    /// <summary>The one colour a pixel has.</summary>
    private static string Name(byte[] pixel) => string.Join('+', Channels.Where((_, i) => pixel[i] > 0));

    private static byte[] Middle(byte[] picture) => picture[(((Size / 2 * Size) + (Size / 2)) * 4)..][..4];
}
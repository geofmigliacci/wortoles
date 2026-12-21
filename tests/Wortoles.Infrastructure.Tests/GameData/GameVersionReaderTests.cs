using System.Text;

using Wortoles.Infrastructure.GameData;

namespace Wortoles.Infrastructure.Tests.GameData;

/// <summary>Over tiny bytecode files with the tables and the instructions that the game's own <c>hlboot.dat</c> has.</summary>
public sealed class GameVersionReaderTests : IDisposable
{
    /// <summary><c>VERSION = "" + GAME_VERSION + "." + ints[1]</c>, as the game compiles it; registers and globals are arbitrary.</summary>
    private static readonly byte[] BuildVersion =
    [
        38, 12, 8, 39, // Field: the main version
        26, 6, 70, 6, 12, // Call2: text + it
        36, 12, 0x84, 0x65, // GetGlobal "."
        26, 6, 70, 6, 12,
        1, 7, 1, // Int: ints[1]
        87, 13, 7, // Ref, then Call2 itos and String.alloc
        26, 3, 0xC0, 0, 0xF4, 0x6F, 7, 13,
        26, 12, 65, 3, 7,
        26, 6, 70, 6, 12,
        36, 8, 0x82, 0xF2, // GetGlobal: the class
        39, 8, 41, 6, // SetField: VERSION
    ];

    private readonly string dir = Directory.CreateTempSubdirectory("wortoles-version-").FullName;

    public void Dispose()
    {
        Directory.Delete(dir, true);
        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Parse_ReadsTheVersionTheCodeBuilds_WithOrWithoutTheGamesOwnHeader(bool gameHeader) =>
        GameVersionReader.Parse(Code([0, 0, .. BuildVersion, 0], gameHeader: gameHeader)).Should().Be("1.0.49997");

    [Fact]
    public void Parse_GivesNothing_RatherThanAGuess()
    {
        GameVersionReader.Parse(Code([0, 0, 0])).Should().BeNull("no instruction builds a version");
        GameVersionReader.Parse(Code([.. BuildVersion, .. BuildVersion])).Should().BeNull("two do");
        GameVersionReader.Parse(Code(BuildVersion[..^1])).Should().BeNull("the code is cut short");
        GameVersionReader.Parse(Code(BuildVersion, "Bread")).Should().BeNull("the text before the build time is no version");
        GameVersionReader.Parse("MZ, not bytecode, but long enough"u8).Should().BeNull();
    }

    [Fact]
    public void Read_FollowsTheFile_AndIsNullWhenItIsMissingOrBroken()
    {
        GameVersionReader reader = new();
        reader.Read(dir).Should().BeNull();

        string file = Path.Combine(dir, "hlboot.dat");
        File.WriteAllBytes(file, Code(BuildVersion));
        reader.Read(dir).Should().Be("1.0.49997");

        File.WriteAllBytes(file, Code(BuildVersion, "1.1"));
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(1));
        reader.Read(dir).Should().Be("1.1.49997", "the game was updated while the editor is open");

        File.WriteAllBytes(file, Code(BuildVersion)[..60]);
        File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddMinutes(2));
        reader.Read(dir).Should().BeNull();
    }

    private static byte[] Code(byte[] instructions, string main = "1.0", bool gameHeader = true)
    {
        string[] texts = ["Bread", main, "2026-12-15_12-37", "Spacing"];
        byte[] data = [.. texts.SelectMany(t => Encoding.UTF8.GetBytes(t + "\0"))];
        byte[] body =
        [
            1, 2, 1, (byte)texts.Length, 0, 0, 0, 0, 0, 0, 0, // flags, ints, floats, texts, then the counts that are skipped
            .. BitConverter.GetBytes(5), .. BitConverter.GetBytes(49997),
            .. BitConverter.GetBytes(0.5),
            .. BitConverter.GetBytes(data.Length), .. data, .. texts.Select(t => (byte)t.Length),
            .. instructions,
        ];
        byte[] own = gameHeader ? [.. BitConverter.GetBytes(24 + body.Length), .. new byte[16]] : [];
        return [.. "HLB"u8, 7, .. own, .. body];
    }
}
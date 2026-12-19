using Wortoles.Infrastructure.Pak;

namespace Wortoles.Infrastructure.Tests.Pak;

public sealed class PakArchiveTests : IDisposable
{
    private readonly string path = Path.GetTempFileName();

    public void Dispose() => File.Delete(path);

    [Fact]
    public void Reads_FilesInFolders_AndWideOffsets()
    {
        // "a" holds "x" (a plain offset), and "big" sits next to it with the 8-byte offset the game uses past 4 GB.
        Write(
            [0, 1, .. BitConverter.GetBytes(2),
            1, .. "a"u8, 1, .. BitConverter.GetBytes(1),
            1, .. "x"u8, 0, .. BitConverter.GetBytes(0), .. BitConverter.GetBytes(2), 0, 0, 0, 0,
            3, .. "big"u8, 2, .. BitConverter.GetBytes(2.0), .. BitConverter.GetBytes(3), 0, 0, 0, 0],
            [1, 2, 3, 4, 5]);
        PakArchive pak = new(path);

        pak.Files.Should().BeEquivalentTo("a/x", "big");
        pak.Read("a/x").Should().Equal(1, 2);
        pak.Read("big").Should().Equal(3, 4, 5);
        pak.Invoking(p => p.Read("x")).Should().Throw<FileNotFoundException>();
    }

    [Fact]
    public void Refuses_WhatIsNotAnArchive()
    {
        File.WriteAllBytes(path, new byte[20]);
        FluentActions.Invoking(() => new PakArchive(path)).Should().Throw<InvalidDataException>().WithMessage("*not a PAK*");

        Write([0, 0], []);
        FluentActions.Invoking(() => new PakArchive(path)).Should().Throw<InvalidDataException>().WithMessage("*not a folder*");
    }

    private void Write(byte[] directory, byte[] data) =>
        File.WriteAllBytes(path, [.. "PAK"u8, 1, .. BitConverter.GetBytes(12 + directory.Length), .. BitConverter.GetBytes(data.Length), .. directory, .. data]);
}
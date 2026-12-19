using Wortoles.Format.Container;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.Format.Tests.Container;

public class SaveContainerTests
{
    [Fact]
    public void WriteThenRead_RoundTripsWithValidSignature()
    {
        SaveContainer c = new SaveContainer();
        SaveFile save = new SaveFile { Header = "hdr"u8.ToArray(), Body = Enumerable.Range(0, 1000).Select(i => (byte)i).ToArray(), Tail = [1, 2] };
        SaveFile back = c.Read(c.Write(save));
        back.SignatureOk.Should().BeTrue();
        back.Body.Should().Equal(save.Body);
        back.Header.Should().Equal(save.Header);
        back.Tail.Should().Equal(save.Tail);
    }

    [Fact]
    public void WriteThenRead_KeepsAnUncompressedBodyUncompressed()
    {
        SaveContainer c = new();
        SaveFile back = c.Read(c.Write(new SaveFile { Body = [4, 1, 2, 3, 5], Compressed = false }));

        (back.Compressed, back.SignatureOk).Should().Be((false, true));
        back.Body.Should().Equal(4, 1, 2, 3, 5);
    }

    [Fact]
    public void Read_RefusesAnotherFile_AndASaveCutShort()
    {
        SaveContainer c = new();
        byte[] save = c.Write(new SaveFile { Header = [1, 2, 3, 4], Body = [5, 6, 7, 8] });

        c.Invoking(x => x.Read("PNG file"u8.ToArray())).Should().Throw<InvalidDataException>().WithMessage("Not a WTA5*");
        c.Invoking(x => x.Read([])).Should().Throw<InvalidDataException>();
        for (int length = 4; length < save.Length; length++)
        {
            c.Invoking(x => x.Read(save[..length])).Should().Throw<InvalidDataException>($"only {length} of {save.Length} bytes are left");
        }
    }

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Read_RealSave_HasValidSignature(string fixture)
    {
        SaveFile s = Fixtures.Read(fixture);
        s.SignatureOk.Should().BeTrue();
    }
}
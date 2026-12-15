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

    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Read_RealSave_HasValidSignature(string fixture)
    {
        SaveFile s = Fixtures.Read(fixture);
        s.SignatureOk.Should().BeTrue();
    }
}
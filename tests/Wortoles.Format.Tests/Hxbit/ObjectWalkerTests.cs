using Wortoles.Format.Container;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.Format.Tests.Hxbit;

public class ObjectWalkerTests
{
    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void Walk_RealSave_ConsumeBodyExactly(string fixture)
    {
        SaveFile s = Fixtures.Read(fixture);
        WalkResult r = new ObjectWalker().Walk(s.Body);
        r.End.Should().Be(s.Body.Length);
        r.Objects.Should().NotBeEmpty();
    }
}
using Wortoles.Format.Hxbit;

namespace Wortoles.Format.Tests.Hxbit;

public class HxbitHeaderTests
{
    [Fact]
    public void Parse_RefusesWhatIsNotHxbit_AndAVersionItDoesNotKnow()
    {
        FluentActions.Invoking(() => HxbitHeader.Parse([4, .. "PNG"u8, 1])).Should().Throw<InvalidDataException>().WithMessage("*not hxbit*");
        FluentActions.Invoking(() => HxbitHeader.Parse([4, .. "HXS"u8, 2])).Should().Throw<InvalidDataException>().WithMessage("*version*");
    }
}
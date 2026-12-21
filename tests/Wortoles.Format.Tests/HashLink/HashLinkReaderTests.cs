using Wortoles.Format.HashLink;

namespace Wortoles.Format.Tests.HashLink;

public class HashLinkReaderTests
{
    [Theory]
    [InlineData(new byte[] { 0x7F }, 127, 1)]
    [InlineData(new byte[] { 0x84, 0x65 }, 0x465, 2)]
    [InlineData(new byte[] { 0xA0, 0x01 }, -1, 2)]
    [InlineData(new byte[] { 0xC0, 0x00, 0xF4, 0x6F }, 0xF46F, 4)]
    [InlineData(new byte[] { 0xE0, 0x00, 0x20, 0x00 }, -0x2000, 4)]
    [InlineData(new byte[0], 0, 0)]
    public void Index_ReadsEachSizeAndSign_AndZeroPastTheEnd(byte[] code, int expected, int length)
    {
        HashLinkReader reader = new(code, 0);

        reader.Index().Should().Be(expected);
        reader.Position.Should().Be(length);
    }

    [Fact]
    public void Instructions_GiveTheirOperands_AndSayWhenTheyAreAnother()
    {
        HashLinkReader reader = new([0, 1, 7, 2, 26, 6, 70, 5, 12, 38, 1, 2, 3], 1);

        reader.Op(HashLinkOp.LoadInt, out int a, out int b).Should().BeTrue();
        (a, b).Should().Be((7, 2));
        reader.Call2(out int result, out int function, out a, out b).Should().BeTrue();
        (result, function, a, b).Should().Be((6, 70, 5, 12));
        reader.Op(HashLinkOp.SetField, out _, out _, out _).Should().BeFalse("it is a Field");
    }

    [Theory]
    [InlineData(4)]
    [InlineData(-1)]
    public void Take_RefusesToLeaveTheFile(long count)
    {
        Action take = () => new HashLinkReader([1, 2, 3], 0).Take(count);

        take.Should().Throw<InvalidDataException>();
        new HashLinkReader([1, 2, 3], 1).Take(2).ToArray().Should().Equal(2, 3);
    }
}
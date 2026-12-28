using Wortoles.Format.Models;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.Format.Tests.Models;

public class DdsImageTests
{
    /// <summary>The first four pixels pick the first, second, third and fourth colour.</summary>
    private const uint EachColor = 0b11_10_01_00;

    [Fact]
    public void Dxt1_MixesTwoColours_OrLeavesAHole_ByTheirOrder()
    {
        DdsImage four = DdsImage.Read(FakeTexture.Create("DXT1", 4, 4, 1, FakeTexture.ColorBlock(FakeTexture.Red, FakeTexture.Blue, EachColor)), 4);
        DdsImage three = DdsImage.Read(FakeTexture.Create("DXT1", 4, 4, 1, FakeTexture.ColorBlock(FakeTexture.Blue, FakeTexture.Red, EachColor)), 4);

        Row(four).Should().Equal(255, 0, 0, 255, 0, 0, 255, 255, 170, 0, 85, 255, 85, 0, 170, 255);
        Row(three).Should().Equal(0, 0, 255, 255, 255, 0, 0, 255, 127, 0, 127, 255, 0, 0, 0, 0);
    }

    [Theory]
    [InlineData(210, 0, new byte[] { 210, 0, 180, 150, 120, 90, 60, 30 })]
    [InlineData(0, 250, new byte[] { 0, 250, 50, 100, 150, 200, 0, 255 })]
    public void Dxt5_HasAlphasOfItsOwn_AndNoHoles(byte first, byte second, byte[] alphas)
    {
        ulong picks = Enumerable.Range(0, 8).Aggregate(0UL, (all, i) => all | ((ulong)i << (3 * i)));
        byte[] alphaBlock = [first, second, .. BitConverter.GetBytes(picks)[..6]];

        DdsImage image = DdsImage.Read(FakeTexture.Create("DXT5", 4, 4, 1, alphaBlock, FakeTexture.ColorBlock(FakeTexture.Blue, FakeTexture.Red, EachColor)), 4);

        Enumerable.Range(0, 8).Select(i => Pixel(image, i % 4, i / 4)[3]).Should().Equal(alphas);
        Pixel(image, 3, 0)[..3].Should().Equal([170, 0, 85], "this would be the hole of a DXT1 texture");
    }

    [Theory, InlineData(8, 8, 255), InlineData(7, 4, 0), InlineData(1, 4, 0)]
    public void Read_TakesTheLargestSizeThatFits_OrTheSmallest(int maxWidth, int width, byte red)
    {
        byte[] large = FakeTexture.ColorBlock(FakeTexture.Red, 0);
        byte[] file = FakeTexture.Create("DXT1", 8, 8, 2, large, large, large, large, FakeTexture.ColorBlock(FakeTexture.Blue, 0));

        DdsImage image = DdsImage.Read(file, maxWidth);

        (image.Width, image.Height).Should().Be((width, width));
        Pixel(image, 0, 0).Should().Equal([red, 0, (byte)(255 - red), 255]);
    }

    [Fact]
    public void Read_CutsTheBlocksAtTheEdge()
    {
        DdsImage image = DdsImage.Read(FakeTexture.Create("DXT1", 6, 3, 1, FakeTexture.ColorBlock(FakeTexture.Red, 0), FakeTexture.ColorBlock(FakeTexture.Blue, 0)), 6);

        image.Rgba.Length.Should().Be(6 * 3 * 4);
        Pixel(image, 3, 2).Should().Equal([255, 0, 0, 255]);
        Pixel(image, 5, 2).Should().Equal([0, 0, 255, 255]);
    }

    [Fact]
    public void Read_RefusesOtherFiles()
    {
        byte[] png = FakeTexture.Plain(FakeTexture.Red);
        png[0] = 0x89;

        foreach (byte[] file in new[] { "DDS "u8.ToArray(), png, FakeTexture.Create("DXT3", 4, 4, 1, new byte[16]) })
        {
            FluentActions.Invoking(() => DdsImage.Read(file, 4)).Should().Throw<InvalidDataException>();
        }
    }

    [Fact]
    public void Under_LaysTheTopOver_AsMuchAsTheMaskIsRed()
    {
        DdsImage red = DdsImage.Read(FakeTexture.Plain(FakeTexture.Red), 4);
        DdsImage blue = DdsImage.Read(FakeTexture.Plain(FakeTexture.Blue), 4);
        DdsImage half = DdsImage.Read(FakeTexture.Plain(16 << 11), 4); // 16 of 31, so 131 of 255

        Pixel(red.Under(blue, red), 0, 0).Should().Equal([0, 0, 255, 255]);
        Pixel(red.Under(blue, blue), 0, 0).Should().Equal([255, 0, 0, 255], "the mask has no red");
        Pixel(red.Under(blue, half), 0, 0).Should().Equal([124, 0, 131, 255]);
        DdsImage wide = DdsImage.Read(FakeTexture.Create("DXT1", 8, 4, 1, new byte[16]), 8);
        red.Invoking(r => r.Under(wide, red)).Should().Throw<InvalidDataException>();
        red.Invoking(r => r.Under(blue, wide)).Should().Throw<InvalidDataException>();
    }

    private static byte[] Pixel(DdsImage image, int x, int y) => image.Rgba.Slice(((y * image.Width) + x) * 4, 4).ToArray();

    private static byte[] Row(DdsImage image) => [.. Enumerable.Range(0, 4).SelectMany(x => Pixel(image, x, 0))];
}
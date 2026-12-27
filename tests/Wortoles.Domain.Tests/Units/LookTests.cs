using Wortoles.Domain.Units;

namespace Wortoles.Domain.Tests.Units;

public class LookTests
{
    private static readonly Look Man = new(false, 0, 2, 5, 0, 3, Rgb(0xcea090), Rgb(0xc8b589), Rgb(0x070707), Rgb(0x3e040a));

    [Fact]
    public void WithFace_KeepsWhatGoesWithTheNewFace_AndReplacesTheRest()
    {
        Man.IsValid.Should().BeTrue();
        Man.WithFace(3).Should().Be(Man with { Face = 3 });

        Look other = Man.WithFace(10);

        other.Should().Be(Man with { Face = 10, Hair = 14, SkinColor = Rgb(0xb4aca5), HairColor = Rgb(0x443d37) }, "the ninth hair colour becomes the last of seven");
        (Man with { Hair = Look.Bald }).WithFace(10).Hair.Should().Be(Look.Bald);
        (Man with { Hair = 1 }).WithFace(8).Hair.Should().Be(1, "both sets have this style");
    }

    [Fact]
    public void EveryFaceOfBothSexes_GivesAValidLook()
    {
        foreach (Look look in new[] { Man, Man.WithWoman(true) })
        {
            look.Faces.Select(look.WithFace).Should().OnlyContain(l => l.IsValid && l.WithWoman(!l.Woman).IsValid);
        }

        Man.WithWoman(true).Beard.Should().Be(Look.WomansBeard);
        Man.WithWoman(true).WithWoman(false).Should().Be(Man with { Beard = Look.Shaven });
        Man.WithFace(17).WithWoman(true).Face.Should().Be(16, "the game keeps that face for itself");
    }

    [Fact]
    public void IsValid_RefusesWhatTheGameDoesNotOffer()
    {
        Look[] wrong = [Man with { Face = 18 }, Man with { Hair = 14 }, Man with { Beard = Look.WomansBeard }, Man with { Tattoo = 36 }, Man with { SkinColor = 0 }, Man with { Woman = true }];

        wrong.Should().OnlyContain(l => !l.IsValid);
    }

    private static int Rgb(int color) => color | unchecked((int)0xff000000);
}
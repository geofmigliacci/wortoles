using Wortoles.Domain.Units;

namespace Wortoles.Domain.Tests.Units;

public class HorseLookTests
{
    [Fact]
    public void WithPattern_KeepsItsColour_OrPicksOneThatShows()
    {
        HorseLook white = new(false, 1);
        white.WithPattern(3).Should().Be(white with { Pattern = 3, PatternColor = 2 });
        white.WithPattern(3).WithPattern(0).Should().Be(white);
        (white with { Pattern = 1, PatternColor = 9 }).WithPattern(3).PatternColor.Should().Be(9);
        new HorseLook(false, 2).WithPattern(3).PatternColor.Should().Be(1);
    }

    [Fact]
    public void IsValid_RefusesWhatTheGameDoesNotHave()
    {
        HorseLook[] wrong = [new(false, 0), new(false, 14), new(true, 12), new(false, 1, 9, 2), new(false, 1, 1), new(false, 1, 0, 2), new(false, 1, 0, 0, 9), new(false, 1, 0, 0, 0, -1), new(true, 1, 0, 0, 1)];

        wrong.Should().OnlyContain(l => !l.IsValid);
        new HorseLook(false, 13, 8, 13, 8, 8).IsValid.Should().BeTrue();
        new HorseLook(true, 11).IsValid.Should().BeTrue();
        new HorseLook(false, 1).CoatColors.Should().OnlyHaveUniqueItems("a coat is chosen by its colour");
        new HorseLook(true, 1).CoatColors.Should().OnlyHaveUniqueItems();
    }
}
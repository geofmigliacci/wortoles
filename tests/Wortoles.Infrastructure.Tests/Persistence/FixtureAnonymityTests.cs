using System.Text;
using System.Text.RegularExpressions;

using Wortoles.Format.Container;
using Wortoles.Format.Hxbit;

namespace Wortoles.Infrastructure.Tests.Persistence;

public class FixtureAnonymityTests
{
    /// <summary>The repository is public: a committed save must not carry anyone's account id, name or save name.</summary>
    [Theory]
    [MemberData(nameof(Fixtures.All), MemberType = typeof(Fixtures))]
    public void EverySaveHoldsOnlyPlaceholders(string fixture)
    {
        SaveFile save = Fixtures.Read(fixture);
        string text = Encoding.Latin1.GetString(save.Header) + Encoding.Latin1.GetString(save.Body);

        IEnumerable<string> real = Regex.Matches(text, "S[0-9a-f]{8}")
            .Select(m => m.Value)
            .Where(id => !id.StartsWith("S0000000", StringComparison.Ordinal))
            .Distinct();

        real.Should().BeEmpty("add it with add-fixture (see tests/Fixtures/README.md)");

        Regex.Matches(text, "<font color=\"#[0-9A-Fa-f]{6}\">([^<]*)</font>")
            .Select(m => m.Groups[1].Value)
            .Where(name => !Regex.IsMatch(name, "^Player[0-9]+$"))
            .Should().BeEmpty("player names in the game's log lines must be Player1..N");

        text.Should().NotContain("WTA5", "an embedded save is compressed, so nothing in it can be checked");
        new ObjectWalker().Walk(save.Body, new HashSet<string> { "st.GameState" })
            .Objects.Single(o => o.Class == "st.GameState" && o.Fields is not null).Fields!["gameName"].Value.Should().Be("Save");
    }
}
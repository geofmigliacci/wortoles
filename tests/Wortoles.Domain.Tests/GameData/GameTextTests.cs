using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Tests.GameData;

public class GameTextTests
{
    [Fact]
    public void Fill_ReplacesValuesAndAttributeNames_AndKeepsUnknownTokens()
    {
        Dictionary<string, string> attrs = new() { ["Strength"] = "Strength" };
        GameText.Fill("[Strength] increased by ::percent_value::.", 5, attrs).Should().Be("Strength increased by 5%.");
        GameText.Fill("into a ::werewolfKind:: by ::value::%", 15, attrs).Should().Be("into a werewolf by 15%");
        GameText.Fill("Reduced by ::value::", 1, attrs).Should().Be("Reduced by 1");
        GameText.Fill("[Foo] of ::target::, ::percent::", (double?)null, attrs).Should().Be("[Foo] of another unit, ::percent::");
        GameText.Fill("::levelAttribute(Con,%)::, ::levelAttribute(Mov, us)::, ::levelAttribute(Guard,s)::", k => k switch { "attr:Con" => -10, "attr:Mov" => -10, "attr:Guard" => 3, _ => null }, attrs).Should().Be("-10%, 10, +3");
        Dictionary<string, string> names = new() { ["Burning"] = "Burning", ["Chest"] = "Camp Chest" };
        GameText.Fill("[Burning], [Chest]: ::val:: and ::max::", k => k == "val" ? 2.5 : k == "max" ? 50 : null, names).Should().Be("Burning, Camp Chest: 2.5 and 50");
    }

    [Fact]
    public void PlainText_FillsLeftoversAndDropsGameMarkers()
    {
        GameText.PlainText("Deals [DMG] to the target. (Current: 0)").Should().Be("Deals damage to the target.");
        GameText.PlainText("Up by ::value::, [Burning] too").Should().Be("Up by X, Burning too");
        GameText.PlainText("Stackable (maximum ::max::%, currently ::value_stack::%).").Should().Be("Stackable.");
        GameText.PlainText(null).Should().BeNull();
    }
}
using System.Xml.Linq;

using Wortoles.Infrastructure.GameData.Texts;

namespace Wortoles.Infrastructure.Tests.GameData.Texts;

public class GameTextsTests
{
    private static readonly GameTexts Texts = new("en", XDocument.Parse("""
        <cdb>
          <sheet name="status"><Fury><name>Old</name></Fury><Fury><name>Fury</name></Fury></sheet>
          <sheet name="item"><Oil><name>[Fury] Oil</name><desc>First line.<br/>Second line.</desc></Oil></sheet>
          <sheet name="icon"><Fury><text>Another fury</text></Fury><Vigilance><text>Vigilance</text></Vigilance></sheet>
          <sheet name="constant"><PathMight><props.bonuses><line0><title>Sturdy</title></line0></props.bonuses></PathMight></sheet>
        </cdb>
        """));

    [Fact]
    public void Find_KeepsLineBreaks_AndTheLastEntryOfARepeatedId()
    {
        Texts.Find("item", "Oil")!.Description.Should().Be("First line.\nSecond line.");
        Texts.Find("status", "Fury")!.Name.Should().Be("Fury");
        Texts.Find("status", "Missing").Should().BeNull();
        Texts.Find("missing", "Fury").Should().BeNull();
        Texts.Sheet("missing").Should().BeEmpty();
    }

    [Fact]
    public void Find_KeepsTheTextOfInnerElements_NotComments()
    {
        GameTexts texts = new("en", XDocument.Parse("<cdb><sheet name=\"item\"><Oil><name>A <b>thick</b><!-- note --> oil</name></Oil></sheet></cdb>"));
        texts.Find("item", "Oil")!.Name.Should().Be("A thick oil");
    }

    [Fact]
    public void Names_FillsNamesBuiltOnOthers_AndTheFirstSheetWins() =>
        Texts.Names.Should().BeEquivalentTo(new Dictionary<string, string> { ["Fury"] = "Fury", ["Oil"] = "Fury Oil", ["Vigilance"] = "Vigilance" });

    [Fact]
    public void RewardTitle_StartsAtLevel2()
    {
        Texts.RewardTitle("PathMight", 2).Should().Be("Sturdy");
        Texts.RewardTitle("PathMight", 3).Should().BeNull();
        Texts.RewardTitle("PathCrime", 2).Should().BeNull();
    }

    [Fact]
    public void None_IsTheFrenchOfTheDataFile()
    {
        GameTexts none = GameTexts.None("missing");
        (none.IsEmpty, none.Language, none.Problem).Should().Be((true, "fr", "missing"));
        none.Names.Should().BeEmpty();
        Texts.IsEmpty.Should().BeFalse();
    }
}
using System.Xml.Linq;

using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData.Texts;

namespace Wortoles.Infrastructure.Tests.GameData.Texts;

public class GameTranslatorTests
{
    private static readonly string[] Sheets = ["item", "trait", "unitClass", "skill", "icon", "counter", "bonus"];

    private readonly GameTranslator translator = new();

    [Fact]
    public void TranslateItems_NamesTheItemsATextPointsTo()
    {
        Dictionary<string, Item> items = new()
        {
            ["Oil"] = NewItem("Oil", "Huile"),
            ["Bread"] = NewItem("Bread", "Pain"),
            ["Mix"] = NewItem("Mix", "Concentré"),
        };
        GameTexts texts = Texts("""
            <sheet name="item">
              <Oil><name>Brave Oil</name></Oil>
              <Mix>
                <name>&lt;item&gt;Oil&lt;/item&gt; Concentrate</name>
                <desc>Needs &lt;item&gt;Bread&lt;/item&gt; and &lt;item&gt;Ghost&lt;/item&gt;.</desc>
              </Mix>
            </sheet>
            """);

        translator.TranslateItems(items, texts);

        items["Mix"].Name.Should().Be("Brave Oil Concentrate");
        items["Mix"].Description.Should().Be("Needs Pain and Ghost."); // no English name, then no such item
        items["Bread"].Name.Should().Be("Pain");
    }

    [Fact]
    public void WhatHasNoTranslation_KeepsTheTextOfTheDataFile()
    {
        Dictionary<string, Item> items = new() { ["A"] = NewItem("A", "Objet") with { Description = "Un objet" } };
        Dictionary<string, Trait> traits = new() { ["A"] = new("A", "Trait", "Donne ::value::", 1, true, [], new Dictionary<string, double> { ["value"] = 5 }) };
        Dictionary<string, UnitClass> classes = new() { ["A"] = new("A", "Classe", 0, null, 0, []) };
        Dictionary<string, Skill> skills = new() { ["A"] = new("A", "Talent", "Un talent", null) };
        Dictionary<string, string> groups = new() { ["A"] = "Groupe" };
        Way way = new("A", "Voie", "Une voie", null, [new Challenge("A", 1, "Défi", "Un défi", 3)], [], [new WayReward(2, "Titre", "Donne ::value::", "A", 4)]);
        GameTexts texts = Texts(string.Concat(Sheets.Select(s => $"<sheet name=\"{s}\"><A/><Unknown><name>Ghost</name></Unknown></sheet>")));

        translator.TranslateItems(items, texts);
        translator.TranslateTraits(traits, texts);
        translator.TranslateClasses(classes, texts);
        translator.TranslateSkills(skills, texts);
        translator.TranslateGroups(groups, texts);
        Way translated = translator.TranslateWays([way], texts).Should().ContainSingle().Subject;

        (items["A"].Name, items["A"].Description).Should().Be(("Objet", "Un objet"));
        (traits["A"].Name, traits["A"].Description).Should().Be(("Trait", "Donne 5"));
        classes["A"].Name.Should().Be("Classe");
        (skills["A"].Name, skills["A"].Description).Should().Be(("Talent", "Un talent"));
        groups["A"].Should().Be("Groupe");
        new[] { items.Count, traits.Count, classes.Count, skills.Count, groups.Count }.Should().OnlyContain(n => n == 1, "a text alone adds nothing");
        (translated.Name, translated.Description).Should().Be(("Voie", "Une voie"));
        (translated.Rewards[0].Title, translated.Rewards[0].Text).Should().Be(("Titre", "Donne 4"));
        (translated.Challenges[0].Name, translated.Challenges[0].Description).Should().Be(("Défi", "Un défi"));
    }

    [Fact]
    public void TranslateWays_FillsTheNumbersOfRewardsAndChallenges()
    {
        Way way = new("PathMight", "Puissance", null, null, [new Challenge("Kills", 1, "Tuer", null, 30)], [], [new WayReward(2, null, null, "Armor", 8)]);
        GameTexts texts = Texts("""
            <sheet name="icon"><PathMight><text>Power</text><desc>Fight.</desc></PathMight></sheet>
            <sheet name="bonus"><Armor><desc>Armour ::percent::</desc></Armor></sheet>
            <sheet name="counter"><Kills><name>Slayer</name><desc>Kill ::value:: enemies</desc></Kills></sheet>
            <sheet name="constant"><PathMight><props.bonuses><line0><title>Sturdy</title></line0></props.bonuses></PathMight></sheet>
            """);

        Way translated = translator.TranslateWays([way], texts).Should().ContainSingle().Subject;

        (translated.Name, translated.Description).Should().Be(("Power", "Fight."));
        (translated.Rewards[0].Title, translated.Rewards[0].Text).Should().Be(("Sturdy", "Armour 8%"));
        (translated.Challenges[0].Name, translated.Challenges[0].Description).Should().Be(("Slayer", "Kill 30 enemies"));
    }

    private static GameTexts Texts(string sheets) => new("en", XDocument.Parse($"<cdb>{sheets}</cdb>"));

    private static Item NewItem(string id, string name) => new(id, name, null, null, 1, 1);
}
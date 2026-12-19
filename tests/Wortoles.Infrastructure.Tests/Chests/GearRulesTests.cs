using Wortoles.Domain;
using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;

namespace Wortoles.Infrastructure.Tests.Chests;

/// <summary>What stars, level and rarity make of gear. The bow's numbers were read in the game.</summary>
public class GearRulesTests
{
    [Fact]
    public async Task BeastsBow_IsWhatTheGameShows()
    {
        Item bow = (await TestGame.LoadAsync()).Find("BowLegendaryCraftIR2")!;

        GearRules.Stats(bow, 3, 17).Select(s => (s.Name, s.Value)).Should().Equal(("Dexterity", 170));
        GearRules.RequiredLevel(bow, 17).Should().Be(15);
        GearRules.Price(bow, 3, 17).Should().Be(690, "the game shows 483, the 70% this player's merchants pay");
        (bow.TypeName, bow.Weight, bow.IsUpgradable).Should().Be(("Bow", 1.5, true));
        bow.Skill!.Name.Should().Be("Beast's Shot");
        bow.Skill.Description.Should().StartWith("Deals 80-100% Dexterity damage to the target.").And.Contain("increased by 15%");
        bow.Skill.Notes.Select(n => (n.Name, n.Description, HasIcon: n.Icon is not null)).Should().Equal(
            ("Vigilance", "Cannot be used if this unit is engaged in combat.", false),
            ("Mark of the Beast", "When consumed, this unit loses 5% of its maximum Health.", true));
    }

    [Fact]
    public async Task FixedStats_IgnoreRarityAndStars_ExceptGuard()
    {
        Item armor = (await TestGame.LoadAsync()).Find("HeavyArmorLegendaryChampionArenaE1")!;

        Dictionary<string, double> plain = GearRules.Stats(armor, 0, 1).ToDictionary(s => s.Attribute, s => s.Value);
        Dictionary<string, double> best = GearRules.Stats(armor, 3, 1).ToDictionary(s => s.Attribute, s => s.Value);

        best["Movement"].Should().Be(-2, "its type adds it").And.Be(plain["Movement"]);
        best["Guard"].Should().Be(plain["Guard"] + 3);
        best["Armor"].Should().Be(Math.Floor((plain["Armor"] * 1.3) + 0.5)).And.BeLessThan(90, "the 90 is for quality 10");
        GearRules.Stats(armor, 10, 1).Single(s => s.Attribute == "Armor").Value.Should().Be(135, "only foes have it so");
    }

    [Fact]
    public void Helmets_GainMoreFromStars()
    {
        ItemStat armor = new("Armor", 100, 0);
        Item Gear(string type) => new(type, type, type, new IconRef("a.png", 0, 0, 1, 1), 1, 1, null, [armor]);

        GearRules.Stats(Gear("HelmetLight"), 1, 1).Single().Value.Should().Be(130);
        GearRules.Stats(Gear("ArmorLight"), 1, 1).Single().Value.Should().Be(110);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 2)]
    [InlineData(16, 15)]
    public void RequiredLevel_IsOneBelowTheItems(int level, int required) =>
        GearRules.RequiredLevel(new Item("Bow", "Bow", "Bow", null, 1, 1), level).Should().Be(required);
}
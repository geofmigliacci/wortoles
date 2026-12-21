using Wortoles.App.Pages.Inventory;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Inventory;

public class ItemEffectTextTests
{
    [Theory]
    [InlineData("LayerRareDexterityCritical", "Dexterity +4 · Critical Hit +6%")]
    [InlineData("LayerRareMoveNoArmor", "Armor -9 · Movement +4")]
    [InlineData("OilHemorraghe1", "Every time a skill deals damage to a bleeding enemy, has a 25% chance to trigger Bleeding damage.")]
    [InlineData("OilAntiHorse", "Stability damage +1\nDamage increased by 35% against targets whose maximum Health is greater than this unit's.")]
    [InlineData("RatBait", null)]
    public void Describe_SaysTheStatsThenTheSkill_OrNothing(string kind, string? expected) =>
        new ItemEffectText().Describe(TestGame.Data.Find(kind)!).Should().Be(expected);

    [Fact]
    public void Describe_LeavesNoGameMarkerInAnyOilOrReinforcement_AndOnlyRatBaitDoesNothing()
    {
        ItemEffectText effects = new();
        Dictionary<string, string?> texts = TestGame.Data.Items.Where(i => i.IsOil || i.Type == "ArmorLayer").ToDictionary(i => i.Kind, effects.Describe);

        texts.Where(t => t.Value is null).Select(t => t.Key).Should().Equal("RatBait");
        texts.Values.OfType<string>().Should().NotContain(t => t.Contains("::") || t.Contains('[') || t.Contains('<') || t.Contains(" X"));
    }
}
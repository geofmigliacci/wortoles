using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.Persistence;

using static Wortoles.Infrastructure.Tests.Chests.ChestSupport;

namespace Wortoles.Infrastructure.Tests.Chests;

/// <summary>The chest refuses what the game would crash on or what cannot be written back; each refusal leaves it as it was.</summary>
public class ChestGuardTests
{
    [Fact]
    public void Count_MustBeAtLeastOne_AndBelowTheLimit()
    {
        ChestItem item = Fixtures.Open(Fixtures.ThreePlayers).Campaign.Host.Chest!.Items[0];
        FluentActions.Invoking(() => item.Count = 0).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => item.Count = int.MaxValue).Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Gear_RefusesBadStarsAndLevels_AndItemsWithoutThem()
    {
        Chest chest = Fixtures.Open(Fixtures.ThreePlayers).Campaign.Host.Chest!;
        ChestItem gear = chest.Items.First(i => i.IsGear);
        FluentActions.Invoking(() => gear.SetGear(4, 1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => gear.SetGear(-1, 1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => gear.SetGear(0, 0)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => gear.SetGear(0, 18)).Should().Throw<ArgumentOutOfRangeException>();
        ChestItem plain = chest.Items.First(i => !i.IsGear);
        FluentActions.Invoking(() => plain.SetGear(1, 1)).Should().Throw<InvalidOperationException>().WithMessage("*no stars*");
    }

    [Fact]
    public void UsageAndOils_AreRefusedWhereTheyDoNotFit()
    {
        // The chests of Fixtures.ThreePlayers hold no consumable, so writing a usage is covered by the same SetInt path as stars and level.
        Chest chest = Fixtures.Open(Fixtures.ThreePlayers).Campaign.Host.Chest!;
        ChestItem plain = chest.Items[0];
        FluentActions.Invoking(() => plain.Usage = 3).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => plain.Usage = -1).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => chest.Items.First(i => !i.IsWeapon).SetOils([])).Should().Throw<InvalidOperationException>();
        FluentActions.Invoking(() => chest.Items.First(i => i.IsWeapon).SetOils([new ItemOil("OilX", "Battle")])).Should().Throw<NotSupportedException>();
    }

    [Fact]
    public void Add_RefusesBadFields_UnsupportedItems_AndSpotsThatAreTaken()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        Chest chest = doc.Campaign.Host.Chest!;
        FluentActions.Invoking(() => chest.Add(Bread, 0)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => chest.Add(Armor, 1, 4, 1)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => chest.Add(Armor, 1, 0, 18)).Should().Throw<ArgumentOutOfRangeException>();
        FluentActions.Invoking(() => chest.Add(Bread with { Type = "Gold" }, 1)).Should().Throw<NotSupportedException>();
        FluentActions.Invoking(() => chest.Add(new Item("HideoutMap", "Map", "Map", Icon, 1, 1), 1)).Should().Throw<NotSupportedException>();
        FluentActions.Invoking(() => chest.Add(Bread with { Cols = 99 }, 1)).Should().Throw<InvalidOperationException>().WithMessage("*wider*");
        FluentActions.Invoking(() => chest.Add(Bread, 1, at: chest.Items[0].Cell)).Should().Throw<InvalidOperationException>().WithMessage("*does not fit*");
        doc.HasChanges.Should().BeFalse();
    }

    [Fact]
    public void Move_OntoAnotherItem_OffTheEdge_OrOfADeletedOne_IsRefused()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        Chest chest = doc.Campaign.Host.Chest!;
        ChestItem a = chest.Items[0];
        ChestItem b = chest.Items[1];

        FluentActions.Invoking(() => chest.Move(a, b.Cell)).Should().Throw<InvalidOperationException>().WithMessage("*does not fit*");
        FluentActions.Invoking(() => chest.Move(a, -1)).Should().Throw<InvalidOperationException>();
        doc.Build().Body.Should().Equal(doc.File.Body, "a refused move changes nothing");

        chest.Remove(b);
        FluentActions.Invoking(() => chest.Move(b, a.Cell)).Should().Throw<InvalidOperationException>().WithMessage("*deleted*");
    }

    [Fact]
    public void Reinforcements_ThreeAtMost_AndOnlyArmorLayers()
    {
        SaveDocument d = Fixtures.Open(Fixtures.Cavalier);
        Chest chest = d.Campaign.Host.Chest!;
        ChestItem armor = chest.Items.First(i => i.CanHaveLayers && i.Layers.Count == 0);
        FluentActions.Invoking(() => chest.AddLayer(armor, "Wood")).Should().Throw<ArgumentException>();
        for (int n = 0; n < ChestItem.MaxLayers; n++)
        {
            chest.AddLayer(armor, "LayerCommonGuard");
        }

        FluentActions.Invoking(() => chest.AddLayer(armor, "LayerCommonGuard")).Should().Throw<InvalidOperationException>();
        chest.Items.Where(i => i.IsWeapon).Should().OnlyContain(i => !i.CanHaveLayers);
    }
}
using Wortoles.Domain.Chests;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;
using Wortoles.Infrastructure.Persistence;

using static Wortoles.Infrastructure.Tests.Chests.ChestSupport;

namespace Wortoles.Infrastructure.Tests.Chests;

public class ChestTests
{
    private static readonly Item Sword = new("TestSword", "Sword", "Sword", Icon, 1, 2);

    [Fact]
    public void Players_ListsEveryone_HostFirst_EachWithTheirChest()
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);
        IReadOnlyList<Player> players = doc.Campaign.Players;

        players.Select(p => p.Name).Order().Should().Equal("Player1", "Player2", "Player3");
        players.Should().ContainSingle(p => p.IsHost).Which.Should().BeSameAs(doc.Campaign.Host);
        players.Select(p => p.Chest!.Items.Count).Distinct().Count().Should().Be(3); // three different chests
        doc.Campaign.Host.Ways.Should().NotBeEmpty("the save's one progress is the host's");
    }

    [Fact]
    public void Add_PlainGearAndWeapon_RoundTrip()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        Chest chest = doc.Campaign.Host.Chest!;
        int before = chest.Items.Count;

        int breadUid = chest.Add(Bread, 12).ItemUid;
        int armorUid = chest.Add(Armor, 1, 2, 5).ItemUid;
        int weaponUid = chest.Add(Sword, 1, 3, 17).ItemUid;
        save.Save(doc);

        Chest after = save.Open().Campaign.Host.Chest!;
        after.Items.Count.Should().Be(before + 3);
        ChestItem b = after.Items.Single(i => i.ItemUid == breadUid);
        (b.Kind, b.Count).Should().Be(("Bread", 12));
        ChestItem a = after.Items.Single(i => i.ItemUid == armorUid);
        (a.Quality, a.Level).Should().Be((2, 5));
        ChestItem w = after.Items.Single(i => i.ItemUid == weaponUid);
        (w.Quality, w.Level).Should().Be((3, 17));
    }

    [Fact]
    public void Add_EveryAnimalCollar_RoundTrips()
    {
        Item[] collars = [.. TestGame.Data.Items.Where(i => i.Type == "CollarAccessory")];
        collars.Should().Contain(i => i.Name == "Beast Collar").And.OnlyContain(i => i.CanBeAdded && !i.IsGear);
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);

        int[] added = [.. collars.Select(c => doc.Campaign.Host.Chest!.Add(c, 1).ItemUid)];

        Fixtures.RoundTrip(doc).Campaign.Host.Chest!.Items.Where(i => added.Contains(i.ItemUid)).Select(i => i.Kind)
            .Should().BeEquivalentTo(collars.Select(c => c.Kind));
    }

    /// <summary>The game creates a lance as a weapon, a pony's or war horse's armor as an armor, and saddle gear as a plain item.</summary>
    [Theory]
    [InlineData("Lance", 17, ItemCategory.Weapon)]
    [InlineData("HorseArmor", 3, ItemCategory.Armor)]
    [InlineData("LightWarHorseArmor", 1, ItemCategory.Armor)]
    [InlineData("MediumWarHorseArmor", 1, ItemCategory.Armor)]
    [InlineData("HeavyWarHorseArmor", 5, ItemCategory.Armor)]
    [InlineData("SaddleAccessory", 15, ItemCategory.Plain)]
    public void Add_EveryPieceOfHorseGear_RoundTrips(string type, int count, ItemCategory category)
    {
        Item[] items = [.. TestGame.Data.Items.Where(i => i.Type == type && i.CanBeAdded)];
        items.Should().HaveCount(count);
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);

        int[] added = [.. items.Select(i => doc.Campaign.Host.Chest!.Add(i, 1, 2, 5).ItemUid)];

        ChestItem[] back = [.. Fixtures.RoundTrip(doc).Campaign.Host.Chest!.Items.Where(i => added.Contains(i.ItemUid))];
        back.Select(i => i.Kind).Should().BeEquivalentTo(items.Select(i => i.Kind));
        back.Should().OnlyContain(i => i.Category == category && (!i.IsGear || (i.Quality == 2 && i.Level == 5)));
    }

    /// <summary>The types of the QoLLU mod, which the test game data does not have: the game creates a wand as a weapon and a mage book as a plain item.</summary>
    [Theory]
    [InlineData("Wand", ItemCategory.Weapon, 2, 5)]
    [InlineData("MageBook", ItemCategory.Plain, 0, 0)]
    public void Add_AWandOrAMageBook_RoundTrips(string type, ItemCategory category, int quality, int level)
    {
        SaveDocument doc = Fixtures.Open(Fixtures.ThreePlayers);

        int uid = doc.Campaign.Host.Chest!.Add(Bread with { Kind = type + "Test", Type = type }, 1, quality, level).ItemUid;

        ChestItem back = Fixtures.RoundTrip(doc).Campaign.Host.Chest!.Items.Single(i => i.ItemUid == uid);
        (back.Kind, back.Category, back.Quality, back.Level).Should().Be((type + "Test", category, quality, level));
    }

    [Fact]
    public void Move_PastTheEndOfTheArray_GrowsIt()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        Chest before = doc.Campaign.Host.Chest!;
        ChestItem item = before.Items[0];
        int target = ((before.Rows + 1) * before.Width) + 2;

        before.Move(item, target);
        save.Save(doc);

        Chest after = save.Open().Campaign.Host.Chest!;
        after.Items.Single(i => i.ItemUid == item.ItemUid).Cell.Should().Be(target);
        after.CellCount.Should().Be(target + 1);
    }

    [Fact]
    public void Move_WithCountEditDeleteAndAdd_AllLand()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        Chest chest = doc.Campaign.Host.Chest!;
        int before = chest.Items.Count;
        ChestItem stack = chest.Items.First(i => i.Count > 1);
        ChestItem gone = chest.Items.First(i => i.ItemUid != stack.ItemUid);

        stack.Count = 777;
        chest.Remove(gone);
        chest.Move(stack, gone.Cell); // into the deleted item's old cell
        int added = chest.Add(Bread, 5).ItemUid;
        save.Save(doc);

        Chest after = save.Open().Campaign.Host.Chest!;
        ChestItem s = after.Items.Single(i => i.ItemUid == stack.ItemUid);
        (s.Cell, s.Count).Should().Be((gone.Cell, 777));
        after.Items.Should().NotContain(i => i.ItemUid == gone.ItemUid);
        after.Items.Single(i => i.ItemUid == added).Count.Should().Be(5);
        after.Items.Count.Should().Be(before + 1 - 1);
    }

    [Fact]
    public void Gear_RoundTrips()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        ChestItem gear = doc.Campaign.Host.Chest!.Items.First(i => i.IsGear);

        gear.SetGear(3, 9);
        save.Save(doc);

        ChestItem back = save.Open().Campaign.Host.Chest!.Items.First(i => i.ItemUid == gear.ItemUid);
        (back.Quality, back.Level).Should().Be((3, 9));
    }

    /// <summary>An item the save mentions elsewhere (an equipped weapon, a second list) cannot be cut out: the other mention would dangle and the save would not read back.</summary>
    [Fact]
    public void Remove_OfEveryItem_DeletesItOrRefusesAndTheSaveStillWrites()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        Chest chest = doc.Campaign.Host.Chest!;
        List<int> refused = [];
        foreach (ChestItem item in chest.Items.ToList())
        {
            try
            {
                chest.Remove(item);
            }
            catch (InvalidOperationException)
            {
                refused.Add(item.ItemUid);
            }
        }

        save.Save(doc);

        save.Open().Campaign.Host.Chest!.Items.Select(i => i.ItemUid).Should().BeEquivalentTo(refused);
    }

    [Fact]
    public void Oils_CanBeSet_ThenCleared()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        ChestItem weapon = doc.Campaign.Host.Chest!.Items.First(i => i.IsWeapon);
        weapon.Oils!.Should().BeEmpty();

        weapon.SetOils([new ItemOil("OilDexterityProc1"), new ItemOil("OilStrengthProcWeak")]);
        save.Save(doc);
        SaveDocument again = save.Open();
        ChestItem oiled = again.Campaign.Host.Chest!.Items.Single(i => i.ItemUid == weapon.ItemUid);
        oiled.Oils!.Select(o => o.Id).Should().Equal("OilDexterityProc1", "OilStrengthProcWeak");

        oiled.SetOils([]);
        save.Save(again);
        save.Open().Campaign.Host.Chest!.Items.Single(i => i.ItemUid == weapon.ItemUid).Oils!.Should().BeEmpty();
    }

    /// <summary>Coop chests can hold the same item object, each in its own cell with its own count.</summary>
    [Fact]
    public void Count_OfAGuestsSharedItem_ChangesTheGuestsStack_NotTheHosts()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        Chest hostChest = doc.Campaign.Host.Chest!;
        Player guest = doc.Campaign.Players.First(p => !p.IsHost);
        ChestItem shared = guest.Chest!.Items.First(i => hostChest.Items.Any(h => h.ItemUid == i.ItemUid));
        int hosts = hostChest.Items.Single(i => i.ItemUid == shared.ItemUid).Count;
        int wanted = shared.Count + 10;

        shared.Count = wanted;
        save.Save(doc);

        SaveDocument back = save.Open();
        back.Campaign.Players.Single(p => p.PlayerUid == guest.PlayerUid).Chest!.Items.Single(i => i.ItemUid == shared.ItemUid).Count.Should().Be(wanted);
        back.Campaign.Host.Chest!.Items.Single(i => i.ItemUid == shared.ItemUid).Count.Should().Be(hosts);
    }

    [Fact]
    public void AGuest_CanMoveASharedItem_AndAddOne_LeavingTheHostsChest()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveDocument doc = save.Open();
        List<(int, int, int)> host = [.. doc.Campaign.Host.Chest!.Items.Select(i => (i.ItemUid, i.Cell, i.Count))];
        Player guest = doc.Campaign.Players.First(p => !p.IsHost);
        Chest chest = guest.Chest!;
        ChestItem shared = chest.Items.First(i => host.Any(h => h.Item1 == i.ItemUid));
        int cell = Enumerable.Range(chest.CellCount, chest.Width).First(c => chest.CanPlace(c, shared.Cols, shared.Rows, shared));

        chest.Move(shared, cell);
        ChestItem added = chest.Add(Bread, 7);
        save.Save(doc);

        SaveDocument back = save.Open();
        Chest written = back.Campaign.Players.Single(p => p.PlayerUid == guest.PlayerUid).Chest!;
        written.Items.Single(i => i.ItemUid == shared.ItemUid).Cell.Should().Be(cell);
        written.Items.Single(i => i.ItemUid == added.ItemUid).Count.Should().Be(7);
        back.Campaign.Host.Chest!.Items.Select(i => (i.ItemUid, i.Cell, i.Count)).Should().Equal(host);
    }
}
using Avalonia.Media;

using Wortoles.App.Pages.Inventory;
using Wortoles.App.Shell;
using Wortoles.Domain.Chests;
using Wortoles.Domain.Players;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Inventory;

public sealed class ChestViewModelTests : MainViewModelTestBase
{
    [Fact]
    public async Task ChestEdits_MarkDirty_AndDeleteRemovesTheTile_UnlessTheItemIsHeldElsewhere()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        vm.Chest.Tiles.Should().NotBeEmpty();
        vm.Editor.IsDirty.Should().BeFalse();

        ChestTileRow tile = vm.Chest.Tiles[0];
        tile.Count += 5;
        vm.Editor.IsDirty.Should().BeTrue();
        tile.Count -= 5;
        vm.Editor.IsDirty.Should().BeFalse();

        int before = vm.Chest.Tiles.Count;
        vm.Chest.SelectedTile = tile;
        vm.Chest.DeleteSelectedCommand.Execute(null);
        vm.Chest.Tiles.Count.Should().Be(before - 1);
        vm.Editor.IsDirty.Should().BeTrue();

        List<string> failures = [];
        vm.Chest.Failed += failures.Add;
        foreach (ChestTileRow other in vm.Chest.Tiles.ToList())
        {
            vm.Chest.SelectedTile = other;
            vm.Chest.DeleteSelectedCommand.Execute(null);
        }

        vm.Chest.Tiles.Count.Should().Be(failures.Count);
        failures.Should().OnlyContain(m => m.Contains("held elsewhere"));
    }

    [Fact]
    public async Task Search_FadesTheItemsThatDoNotMatch_IgnoringCase_AndClearingShowsThemAll()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ChestTileRow first = vm.Chest.Tiles[0];
        vm.Chest.Tiles.Should().Contain(t => t.Name != first.Name, "the fixture's chest holds several kinds of item");

        vm.Chest.Search = first.Name.ToUpperInvariant();

        first.IsDimmed.Should().BeFalse();
        first.TileOpacity.Should().Be(1);
        vm.Chest.Tiles.Where(t => !t.Name.Contains(first.Name, StringComparison.OrdinalIgnoreCase)).Should().NotBeEmpty().And.OnlyContain(t => t.IsDimmed && t.TileOpacity < 1);
        vm.Editor.IsDirty.Should().BeFalse("searching is not an edit");

        vm.Chest.Search = "  ";
        vm.Chest.Tiles.Should().OnlyContain(t => !t.IsDimmed);
    }

    [Fact]
    public async Task Search_AppliesToTheOtherPlayersChest_WhenYouSwitch()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        vm.Chest.Search = "zzz-nothing";

        vm.Chest.SelectedPlayer = vm.Chest.Players[1];

        vm.Chest.Tiles.Should().NotBeEmpty().And.OnlyContain(t => t.IsDimmed);
    }

    [Fact]
    public async Task Search_ThatMatchesNothing_SaysSo_AndItsButtonClearsIt()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        vm.Chest.Notice.Should().BeNull();
        List<string?> raised = [];
        vm.Chest.PropertyChanged += (_, e) => raised.Add(e.PropertyName);

        vm.Chest.Search = "zzz-nothing";

        raised.Should().Contain(nameof(ChestViewModel.Notice));
        vm.Chest.Notice!.Title.Should().Be("No result for \"zzz-nothing\"");

        vm.Chest.Notice.Command!.Execute(null);
        vm.Chest.Search.Should().BeEmpty();
        vm.Chest.Notice.Should().BeNull();

        vm.Chest.Search = vm.Chest.Tiles[0].Name;
        vm.Chest.Notice.Should().BeNull("one item matches");
    }

    [Fact]
    public async Task PlayerPicker_ShowsEachPlayersChest_AndSaveWritesTheEditsOfAll()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ChestViewModel chest = vm.Chest;
        chest.HasPlayers.Should().BeTrue();
        chest.Players.Count.Should().Be(3);
        Player host = chest.Players[0];
        chest.SelectedPlayer.Should().BeSameAs(host);
        List<int> hostUids = [.. chest.Tiles.Select(t => t.Item.ItemUid)];
        int hostCount = chest.Tiles[0].Count;
        chest.Tiles[0].Count += 2;

        Player other = chest.Players[1];
        chest.SelectedPlayer = other;
        chest.Tiles.Select(t => t.Item.ItemUid).Should().NotEqual(hostUids);
        chest.Tiles.Count.Should().Be(other.Chest!.Items.Count);
        ChestTileRow tile = chest.Tiles[0];
        int count = tile.Count;
        tile.Count += 3;

        chest.SelectedPlayer = host;
        chest.Tiles.Select(t => t.Item.ItemUid).Should().Equal(hostUids);
        chest.SelectedPlayer = other;
        chest.Tiles.First(t => t.Item.ItemUid == tile.Item.ItemUid).Count.Should().Be(count + 3);

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        SaveDocument re = Saved();
        re.Campaign.Host.Chest!.Items.Single(i => i.ItemUid == hostUids[0]).Count.Should().Be(hostCount + 2);
        re.Campaign.Players.Single(c => c.PlayerUid == other.PlayerUid).Chest!.Items.Single(i => i.ItemUid == tile.Item.ItemUid).Count.Should().Be(count + 3);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Weapon_StarsAndOils_AreEditedThroughTheTile_AndSaved()
    {
        // No Fixtures.ThreePlayers chest holds a consumable, so the usage edit is not driven from here.
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ChestTileRow weapon = vm.Chest.Tiles.First(t => t.IsWeapon);
        int uid = weapon.Item.ItemUid;
        weapon.HasOils.Should().BeFalse();

        vm.Chest.SelectedTile = weapon;
        await vm.Chest.AddOilCommand.ExecuteAsync(null); // the dialog is cancelled
        weapon.HasOils.Should().BeFalse();
        PickAttachment("OilDexterityProc1");
        await vm.Chest.AddOilCommand.ExecuteAsync(null);
        weapon.AddableOils.Should().NotContain(o => o.Kind == "OilDexterityProc1", "an oil on the weapon is not offered again");
        PickAttachment("OilStrengthProcWeak");
        await vm.Chest.AddOilCommand.ExecuteAsync(null);
        weapon.OilIds.Should().Equal("OilDexterityProc1", "OilStrengthProcWeak");
        weapon.Oils.Should().OnlyContain(o => o.Effect!.StartsWith("Every time a skill deals damage"), "each oil says what it does");
        weapon.CanAddOil.Should().BeFalse($"a weapon takes {ChestItem.MaxOils} oils at most");
        vm.Editor.IsDirty.Should().BeTrue();
        weapon.Oils[0].Command.Execute(null);
        weapon.OilIds.Should().Equal("OilStrengthProcWeak");
        weapon.Oils[0].Command.Execute(null);
        vm.Editor.IsDirty.Should().BeFalse(); // back to the original (none)

        int stars = (weapon.Item.Quality + 1) % 4;
        IImage picture = Substitute.For<IImage>();
        Icons.GetStars(stars).Returns(picture);
        List<string> changed = [];
        weapon.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);
        weapon.Quality = stars;
        changed.Should().Contain(nameof(ChestTileRow.Details), "the numbers on the card follow the stars");
        changed.Should().Contain(nameof(ChestTileRow.Stars));
        weapon.Stars.Should().BeSameAs(picture, "the tile shows its stars");
        weapon.Details.Facts.Where(f => !f.IsStat).Select(f => f.Name).Should().Equal("Required level", "Weight", "Base price");
        weapon.SetOils(["OilStrengthProcWeak"]);
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        ChestItem saved = Saved().Campaign.Host.Chest!.Items.Single(i => i.ItemUid == uid);
        saved.Quality.Should().Be(stars);
        saved.Oils!.Select(o => o.Id).Should().Equal("OilStrengthProcWeak");
    }

    [Fact]
    public async Task Armor_Reinforcements_AreEditedThroughTheTile_ShownOnIt_AndSaved()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        vm.Chest.Tiles.Where(t => !t.CanHaveLayers).Should().OnlyContain(t => t.Layers.Count == 0 && !t.CanAddLayer);
        ChestTileRow armor = vm.Chest.Tiles.First(t => t.CanHaveLayers);
        int uid = armor.Item.ItemUid;
        vm.Chest.SelectedTile = armor;
        PickAttachment("LayerCommonArmor");
        while (armor.CanAddLayer)
        {
            await vm.Chest.AddLayerCommand.ExecuteAsync(null);
        }

        List<string> expected = [.. armor.Layers.Skip(1).Select(l => l.Kind)];
        armor.Layers.Should().HaveCount(ChestItem.MaxLayers);
        armor.Attachments.Should().HaveCount(ChestItem.MaxLayers, "each reinforcement shows on the tile");
        armor.Layers[0].Command.Execute(null);
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        ChestItem saved = Saved().Campaign.Host.Chest!.Items.Single(i => i.ItemUid == uid);
        saved.Layers.Select(l => l.Kind).Should().Equal(expected);
    }

    [Fact]
    public async Task Drag_OutlineFollowsThePointer_StaysInside_AndDropMovesOrSnapsBack()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ChestViewModel chest = vm.Chest;
        ChestTileRow tile = chest.Tiles[0];
        ChestTileRow other = chest.Tiles[1];
        (int startColumn, int startRow) = (tile.Column, tile.Row);
        (int col, int row) = FreeSpot(chest, tile);
        string? failure = null;
        chest.Failed += m => failure = m;
        chest.CanDrop(tile, chest.Columns, 0).Should().BeFalse(); // off the right edge
        chest.TryMove(tile, other.Column, other.Row).Should().BeFalse(); // taken
        chest.Drag.Hover(0, 0);
        chest.Drag.DropVisible.Should().BeFalse("nothing is being dragged");

        chest.Drag.Begin(tile);
        tile.IsDragging.Should().BeTrue();
        chest.Drag.Tile.Should().BeSameAs(tile);
        chest.Drag.MoveGhost(10.5, 20.5);
        (chest.Drag.GhostX, chest.Drag.GhostY).Should().Be((10.5, 20.5));
        chest.Drag.Hover(-5, -5);
        chest.Drag.MoveGhost(-500, -500);
        (chest.Drag.DropX, chest.Drag.DropY, chest.Drag.GhostX, chest.Drag.GhostY).Should().Be((0, 0, 0, 0));
        chest.Drag.Hover(500, 500);
        chest.Drag.MoveGhost(50000, 50000);
        (chest.Drag.DropX + chest.Drag.DropWidth, chest.Drag.DropY + chest.Drag.DropHeight).Should().Be((chest.WidthPx, chest.HeightPx));
        (chest.Drag.GhostX + tile.Width, chest.Drag.GhostY + tile.Height).Should().Be((chest.WidthPx, chest.HeightPx));

        chest.Drag.Hover(col, row);
        chest.Drag.DropVisible.Should().BeTrue();
        chest.Drag.DropValid.Should().BeTrue();
        chest.Drag.End(commit: true);
        chest.Drag.DropVisible.Should().BeFalse();
        tile.IsDragging.Should().BeFalse();
        chest.Drag.Tile.Should().BeNull();
        (tile.Column, tile.Row).Should().Be((col, row));
        (tile.X, tile.Y).Should().Be((col * ChestTileRow.Cell, row * ChestTileRow.Cell));
        vm.Editor.IsDirty.Should().BeTrue();

        chest.Drag.Begin(tile);
        chest.Drag.Hover(other.Column, other.Row);
        chest.Drag.DropValid.Should().BeFalse();
        chest.Drag.End(commit: true);
        (tile.Column, tile.Row).Should().Be((col, row));
        failure.Should().NotBeNull();

        chest.Drag.Begin(tile);
        chest.Drag.Hover(0, 0);
        chest.Drag.End(commit: false); // Esc
        (tile.Column, tile.Row).Should().Be((col, row));

        chest.TryMove(tile, startColumn, startRow).Should().BeTrue(); // back where it started
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Add_ShowsNewTiles_AndSavePutsThemInTheChest()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        ChestViewModel chest = vm.Chest;
        int raised = 0;
        chest.EditsChanged += () => raised++;
        int tiles = chest.Tiles.Count;
        int bread = chest.Tiles.Count(t => t.Item.Kind == "Bread");

        Pick("Bread", count: 3);
        await chest.AddCommand.ExecuteAsync(null);
        Pick("TestArmor", quality: 2, level: 5);
        await chest.AddCommand.ExecuteAsync(null);

        chest.Tiles.Count.Should().Be(tiles + 2);
        chest.Tiles.Count(t => t.IsNew).Should().Be(2);
        chest.Tiles.Single(t => t.Item.Kind == "TestArmor").Rows.Should().Be(2);
        vm.Editor.IsDirty.Should().BeTrue();
        raised.Should().BeGreaterThan(0);

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        List<ChestItem> saved = [.. Saved().Campaign.Host.Chest!.Items];
        saved.Count.Should().Be(tiles + 2);
        saved.Count(i => i.Kind == "Bread").Should().Be(bread + 1);
        saved.Single(i => i.Kind == "TestArmor").Should().Match<ChestItem>(i => i.Quality == 2 && i.Level == 5);
        saved.Should().Contain(i => i.Kind == "Bread" && i.Count == 3);
    }

    [Fact]
    public async Task NewTiles_CanBeDeletedAndMoved_BeforeSaving()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        int tiles = vm.Chest.Tiles.Count;
        Pick("Bread");
        await vm.Chest.AddCommand.ExecuteAsync(null);
        vm.Chest.SelectedTile = vm.Chest.Tiles.Single(t => t.IsNew);
        vm.Chest.DeleteSelectedCommand.Execute(null);
        vm.Chest.Tiles.Count.Should().Be(tiles);
        vm.Editor.IsDirty.Should().BeFalse();

        Pick("Bread");
        await vm.Chest.AddCommand.ExecuteAsync(null);
        Pick("TestArmor");
        await vm.Chest.AddCommand.ExecuteAsync(null);
        ChestTileRow later = vm.Chest.Tiles.Single(t => t.Item.Kind == "TestArmor");
        (int col, int row) = (later.Column, later.Row);
        vm.Chest.SelectedTile = vm.Chest.Tiles.Single(t => t.IsNew && t.Item.Kind == "Bread");
        vm.Chest.DeleteSelectedCommand.Execute(null);
        ChestTileRow kept = vm.Chest.Tiles.Single(t => t.IsNew);
        (kept.Item.Kind, kept.Column, kept.Row).Should().Be(("TestArmor", col, row), "deleting an earlier one leaves the later where it was");

        (col, row) = FreeSpot(vm.Chest, kept);
        vm.Chest.TryMove(kept, col, row).Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Saved().Campaign.Host.Chest!.Items.Single(i => i.Column == col && i.Row == row).Kind.Should().Be("TestArmor");
    }

    [Fact]
    public async Task Save_KeepsTheSelectedItem_OfTheShownPlayer_EvenANewOne()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        vm.Chest.SelectedPlayer = vm.Chest.Players[1];
        ChestTileRow old = vm.Chest.Tiles[1];
        vm.Chest.SelectedTile = old;
        AddGold(vm);
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Chest.SelectedTile!.Item.ItemUid.Should().Be(old.Item.ItemUid);
        vm.Chest.Tiles.Should().Contain(vm.Chest.SelectedTile).And.NotContain(old, "the save was re-read");

        Pick("TestArmor");
        await vm.Chest.AddCommand.ExecuteAsync(null);
        ChestTileRow added = vm.Chest.Tiles.Single(t => t.IsNew);
        vm.Chest.SelectedTile = added;
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Chest.SelectedTile!.Item.ItemUid.Should().Be(added.Item.ItemUid);
        vm.Chest.SelectedTile.Item.Kind.Should().Be("TestArmor");
    }

    [Fact]
    public async Task Add_Cancelled_OrOfAnItemThatCannotBePlaced_ChangesNothing()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        Dialogs.PickItemAsync(Arg.Any<AddItemViewModel>()).Returns(false);
        await vm.Chest.AddCommand.ExecuteAsync(null);
        vm.Chest.Tiles.Should().NotContain(t => t.IsNew);

        string? failure = null;
        vm.Chest.Failed += m => failure = m;
        Pick("TestHuge");
        await vm.Chest.AddCommand.ExecuteAsync(null);

        failure.Should().Contain("wider than the chest");
        vm.Chest.Tiles.Should().NotContain(t => t.IsNew);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    private static (int Col, int Row) FreeSpot(ChestViewModel chest, ChestTileRow tile) =>
        Enumerable.Range(0, chest.GridRows * chest.Columns)
            .Select(i => (Col: i % chest.Columns, Row: i / chest.Columns))
            .First(c => (c.Col != tile.Column || c.Row != tile.Row) && chest.CanDrop(tile, c.Col, c.Row));

    /// <summary>Makes the oil and reinforcement dialogs confirm with the given one, found by its name.</summary>
    private void PickAttachment(string kind) =>
        Dialogs.PickAttachmentAsync(Arg.Any<string>(), Arg.Any<AddItemViewModel>()).Returns(call =>
        {
            AddItemViewModel dialog = call.Arg<AddItemViewModel>();
            dialog.Search = dialog.Results.First(c => c.Kind == kind).Name;
            dialog.Selected = dialog.Results.First(c => c.Kind == kind);
            return true;
        });

    /// <summary>Makes the add-item dialog confirm with the given item and fields.</summary>
    private void Pick(string kind, int count = 1, int quality = 0, int level = 1) =>
        Dialogs.PickItemAsync(Arg.Any<AddItemViewModel>()).Returns(call =>
        {
            AddItemViewModel dialog = call.Arg<AddItemViewModel>();
            dialog.Selected = dialog.Results.First(c => c.Kind == kind);
            dialog.Count = count;
            dialog.Quality = quality;
            dialog.Level = level;
            return true;
        });

    [Fact]
    public async Task Gear_LevelIsEditedThroughTheTile_AndSaved_ButUsesAreForConsumablesOnly()
    {
        // No fixture chest holds a consumable, so editing uses is only checked to be refused here.
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        ChestTileRow gear = vm.Chest.Tiles.First(t => t.IsGear && t.IsEditable);
        int uid = gear.Item.ItemUid;
        int level = gear.Level == ChestItem.MaxLevel ? gear.Level - 1 : gear.Level + 1;
        int uses = gear.Usage;

        gear.Usage = uses + 3;
        gear.Usage.Should().Be(uses);
        vm.Editor.IsDirty.Should().BeFalse();
        gear.Level = level;

        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Saved().Campaign.Host.Chest!.Items.Single(i => i.ItemUid == uid).Level.Should().Be(level);
    }

    [Fact]
    public async Task Armor_KeepsTheReinforcementsItWasSavedWith_WhenOneMoreIsAdded()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        int uid = vm.Chest.Tiles.First(t => t.CanHaveLayers && t.Layers.Count == 0).Item.ItemUid;
        ChestTileRow Armor() => vm.Chest.Tiles.Single(t => t.Item.ItemUid == uid);
        vm.Chest.SelectedTile = Armor();
        PickAttachment("LayerCommonArmor");
        await vm.Chest.AddLayerCommand.ExecuteAsync(null);
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        int first = Armor().Item.Layers.Single().Uid; // the save now holds it

        vm.Chest.SelectedTile = Armor();
        PickAttachment("LayerCommonGuard");
        await vm.Chest.AddLayerCommand.ExecuteAsync(null);
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        ChestItem saved = Saved().Campaign.Host.Chest!.Items.Single(i => i.ItemUid == uid);
        saved.Layers.Select(l => l.Kind).Should().Equal("LayerCommonArmor", "LayerCommonGuard");
        saved.Layers[0].Uid.Should().Be(first, "the saved reinforcement is kept as it was, not written anew");
    }
}
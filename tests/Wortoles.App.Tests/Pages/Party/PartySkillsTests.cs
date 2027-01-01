using Wortoles.App.Pages.Party;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Party;

public sealed class PartySkillsTests : MainViewModelTestBase
{
    [Fact]
    public async Task Skills_PickLockAndSwitchSpecialization_AreEnforced_AndSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = Fighter(vm, "Astingry");
        UnitSkills skills = unit.Skills.Should().BeOfType<UnitSkills>().Which;
        vm.Editor.IsDirty.Should().BeFalse();
        unit.Unit.LearntSkills.Should().Equal("Taunt", "BraveDuel", "ArmorBreaker");
        skills.Specs.Count.Should().Be(2);

        SkillGroup five = skills.Groups.First(g => g.Level == 5);
        five.Tiles.First(t => t.Skill.Id == "Cruelty").ToggleCommand.Execute(null);
        unit.Unit.LearntSkills.Should().Equal("Taunt", "BraveDuel", "Cruelty");
        five.Tiles.Should().ContainSingle(t => t.IsSelected);
        skills.Groups.First(g => g.Level == 0).Tiles.First(t => t.Skill.Id == "FirstAid").ToggleCommand.Execute(null);
        skills.Groups.First(g => g.Level == 0).Tiles.Count(t => t.IsSelected).Should().Be(2);
        unit.Unit.UsedUpgrades.Should().Be(3, "BraveDuel and Cruelty are picks from level 2, and a Destroyer has chosen its specialization; the starting skills stay free");
        SpecTile smasher = skills.Specs.First(s => s.Class.Id == "Smasher");
        skills.CurrentSpec = smasher;
        unit.ClassName.Should().Be(smasher.Name, "the sheet names the class the unit has now");
        unit.Unit.UsedUpgrades.Should().Be(3, "switching specialization does not spend another point");
        vm.Editor.IsDirty.Should().BeTrue();

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        UnitRow after = Fighter(vm, "Astingry");
        after.Unit.Kind.Should().Be("Smasher");
        after.Unit.LearntSkills.Should().Equal("Taunt", "BraveDuel", "FirstAid", "Cruelty");
        after.Unit.UsedUpgrades.Should().Be(3);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Skills_ImprovingOne_Saves_AndUnlearningItDropsTheImprovement()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = Fighter(vm, "Astingry");
        SkillTile improve = unit.Skills!.Improvements.Groups.Should().ContainSingle().Which.Tiles.Should().ContainSingle(t => t.Skill.Id == "Taunt").Which;
        improve.IsSelected.Should().BeFalse();
        vm.Editor.IsDirty.Should().BeFalse();
        int upgrades = unit.Unit.UsedUpgrades;

        improve.ToggleCommand.Execute(null);
        vm.Editor.IsDirty.Should().BeTrue();
        unit.Unit.SkillLevels.Should().Contain("Taunt", 2);
        improve.ToggleCommand.Execute(null);
        vm.Editor.IsDirty.Should().BeFalse("an improvement can be taken back before saving");
        improve.ToggleCommand.Execute(null);

        await vm.Editor.SaveCommand.ExecuteAsync(null);
        UnitRow saved = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid);
        saved.Unit.SkillLevels.Should().Contain("Taunt", 2);
        saved.Unit.UsedUpgrades.Should().Be(upgrades, "an improvement is not a skill pick");
        saved.Skills!.Improvements.Groups.Single().Tiles.Single(t => t.Skill.Id == "Taunt").IsSelected.Should().BeTrue();

        saved.Skills.Groups.SelectMany(g => g.Tiles).Single(t => t.Skill.Id == "Taunt").ToggleCommand.Execute(null);
        saved.Skills.Improvements.Groups.Should().BeEmpty("a skill that is not learned has no improvement");
        saved.Unit.SkillLevels.Should().NotContainKey("Taunt");
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit.SkillLevels.Should().NotContainKey("Taunt");
    }

    [Fact]
    public async Task Cavalier_UnlockingASkill_CompletesItsObjective_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier, TestDoubles.FakeGame());
        UnitRow rider = vm.Party.Units.First(u => u.Unit.Cavalier?.Objective is not null);
        CavalierSkills cavalier = rider.Cavalier.Should().BeOfType<CavalierSkills>().Which;
        rider.HasSkills.Should().BeFalse("the fake game has no Harpooner class");
        vm.Party.SelectedUnit = rider;
        vm.Party.Tabs.Where(t => t.IsShown).Should().Contain(vm.Party.CavalierTab).And.NotContain(vm.Party.SkillsTab);
        cavalier.Groups.Select(g => g.Level).Should().Equal(1, 2);
        vm.Party.Units.Where(u => u.Unit.Cavalier is null).Should().OnlyContain(u => u.Cavalier == null);
        vm.Party.SelectedUnit = vm.Party.VisibleUnits.First(u => u.Cavalier is null);
        vm.Party.CavalierTab.IsShown.Should().BeFalse();
        vm.Editor.IsDirty.Should().BeFalse();

        SkillTile tile = cavalier.Groups.SelectMany(g => g.Tiles).Single(t => t.Skill.Id == "SteelBulwark");
        tile.IsSelected.Should().BeFalse();
        tile.ToggleCommand.Execute(null);
        vm.Editor.IsDirty.Should().BeTrue();
        tile.ToggleCommand.Execute(null);
        vm.Editor.IsDirty.Should().BeFalse("a pick can be taken back before saving");
        tile.ToggleCommand.Execute(null);

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        UnitRow after = vm.Party.Units.First(u => u.Unit.Uid == rider.Unit.Uid);
        after.Unit.Cavalier!.Unlocked.Should().Equal("CrucialPrep", "StrategicStrike", "SteelBulwark");
        after.Unit.Cavalier.Objective!.Id.Should().Be("HorsemanSkilltree13_upgrade");
        after.Cavalier!.Groups.SelectMany(g => g.Tiles).Single(t => t.Skill.Id == "SteelBulwark").IsSelected.Should().BeTrue();
        after.Cavalier.Groups.SelectMany(g => g.Tiles).Single(t => t.Skill.Id == "SteelBulwark").ToggleCommand.Execute(null);
        vm.Editor.IsDirty.Should().BeFalse("an unlocked skill stays unlocked");
    }

    [Fact]
    public async Task Skills_AboveTheUnitsLevel_AreLocked()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = Fighter(vm, "Astingry");
        unit.Level = 3;
        unit.Skills!.Groups.First(g => g.Level == 5).IsLocked.Should().BeTrue();
        unit.Skills.Groups.First(g => g.Level == 2).IsLocked.Should().BeFalse();

        unit.Level = 5;
        unit.Skills.Groups.First(g => g.Level == 5).IsLocked.Should().BeFalse("a level 5 skill is open at level 5");
    }
}
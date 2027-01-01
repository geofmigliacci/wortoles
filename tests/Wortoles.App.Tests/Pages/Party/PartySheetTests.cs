using Avalonia.Media;

using Wortoles.App.Pages.Party;
using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Party;

public sealed class PartySheetTests : MainViewModelTestBase
{
    [Fact]
    public async Task Rename_ShowsTheNewName_AndSaves_AndCancellingChangesNothing()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        UnitRow unit = Fighter(vm, "Ricry");
        Dialogs.RenameFighterAsync("Ricry").Returns((string?)null);
        await unit.RenameCommand.ExecuteAsync(null);
        vm.Editor.IsDirty.Should().BeFalse();

        Dialogs.RenameFighterAsync("Ricry").Returns("Robin");
        await unit.RenameCommand.ExecuteAsync(null);

        (unit.CanRename, unit.Display, vm.Editor.IsDirty).Should().Be((true, "Robin", true));
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Fighter(vm, "Robin").Unit.Uid.Should().Be(unit.Unit.Uid);
    }

    [Fact]
    public async Task Professions_TheCurrentComesFirst_NotAmongTheTraits_AndEditingThemSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = vm.Party.Units.First(u => u.InParty && u.Traits.Jobs.Count >= 2);
        JobRow current = unit.Traits.Jobs[0];
        current.IsCurrent.Should().BeTrue();
        unit.Traits.Jobs.Skip(1).Should().OnlyContain(j => !j.IsCurrent);
        unit.Traits.Rows.Should().NotContain(t => t.Trait == unit.Unit.Traits.Job, "it is edited under Professions");

        current.Level = 99;
        current.Xp = 42;
        unit.Traits.Jobs[1].Xp = 5;

        current.Level.Should().Be(5, "the level stops at the game's highest");
        unit.Traits.Jobs[1].Xp.Should().Be(0, "only the current profession keeps XP");
        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Unit back = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit;
        (back.Traits.Job!.Level, back.Traits.Job.Xp).Should().Be((5, 42));
    }

    [Fact]
    public async Task Professions_AreNotOfferedAsTraits_AndChangingOneSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = vm.Party.Units.First(u => u.InParty && u.Traits.Jobs.Count >= 2);
        unit.Traits.Choices.Should().NotContain(t => t.IsJob);
        unit.Traits.JobChoices.Should().OnlyContain(t => t.IsJob).And.NotBeEmpty();
        string next = unit.Traits.Jobs[1].Name;
        Dialogs.PickTraitAsync(Arg.Any<AddTraitViewModel>()).Returns(unit.Traits.JobChoices.First(t => t.Name == next));

        await unit.Traits.ChangeJobCommand.ExecuteAsync(null);

        unit.Traits.Jobs[0].Name.Should().Be(next);
        unit.Traits.JobText.Should().Be($"Current: {next}");
        unit.Traits.Rows.Should().NotContain(t => t.Trait == unit.Unit.Traits.Job);
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit.Traits.Job!.Name.Should().Be(next);
    }

    [Fact]
    public async Task Lycanthropy_IsChosenOnItsTab_WithItsTrait_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope);
        UnitRow wolf = Fighter(vm, "Thierthert");
        UnitRow other = vm.Party.Units.First(u => u.InParty && u.Lycanthropy is not null && u != wolf);
        wolf.Lycanthropy!.Forms.Single(f => f.IsSelected).Name.Should().Be("Wolf");
        (other.Lycanthropy!.IsInfected, other.Lycanthropy.Mutations.Count).Should().Be((false, 0));

        other.Lycanthropy.Forms.Single(f => f.Name == "Bear").ChooseCommand.Execute(null);
        other.Lycanthropy.IsInfected.Should().BeTrue();
        other.Traits.Rows.Should().ContainSingle(t => t.Kind == "Werewolf");
        wolf.Traits.Rows.Single(t => t.Kind == "Werewolf").RemoveCommand.Execute(null);
        wolf.Lycanthropy.Forms.Single(f => f.IsSelected).Name.Should().Be("Not infected");

        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.Where(u => u.Unit.Lycanthropy.Form is not null).Should().ContainSingle().Which.Display.Should().Be(other.Display);
    }

    [Fact]
    public async Task List_MarksRidersAndLycanthropes_AndFollowsTheForm()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope);
        UnitRow wolf = Fighter(vm, "Thierthert");
        UnitRow rider = Fighter(vm, "Harria");
        (wolf.LycanthropeMark, wolf.RiderMark, wolf.Lycanthropy!.Summary).Should().Be((Icons.LycanthropeMark, null, "Lycanthrope (wolf)"));
        (rider.LycanthropeMark, rider.RiderMark, rider.Lycanthropy!.Summary).Should().Be((null, Icons.RiderMark, null));

        List<string?> told = [];
        rider.PropertyChanged += (_, e) => told.Add(e.PropertyName);
        rider.Lycanthropy.Forms.Single(f => f.Name == "Bear").ChooseCommand.Execute(null);

        (rider.LycanthropeMark, rider.RiderMark, rider.Lycanthropy.Summary).Should().Be((Icons.LycanthropeMark, Icons.RiderMark, "Lycanthrope (bear)"));
        told.Should().Contain(nameof(UnitRow.LycanthropeMark));
    }

    [Fact]
    public async Task List_ShowsTheClassIcon_WithoutASpecializationToo_ButNotForAHorse()
    {
        IconRef? asked = null;
        IImage icon = Substitute.For<IImage>();
        Icons.GetIcon(Arg.Do<IconRef?>(i => asked = i)).Returns(icon);
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope);

        Fighter(vm, "Harria").Emblem.Should().BeNull("she has no specialization");
        Fighter(vm, "Harria").ListClassIcon.Should().Be(icon);
        asked.Should().NotBeNull().And.Be(Fighter(vm, "Harria").Unit.ClassIcon);
        vm.Party.Units.First(u => u.InParty && u.Appearance is HorseAppearance).ListClassIcon.Should().BeNull();
    }

    [Fact]
    public async Task List_DrawsEachHeadOnce_AndAgainOnlyWhenTheLookChanges()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow[] shown = [.. vm.Party.VisibleUnits.Where(u => u.Appearance is not null)];
        await Icons.Received(shown.Length).DrawHeadAsync(Arg.Any<UnitLook>());
        UnitRow unit = shown.First(u => u.Appearance is FighterAppearance { Sex: 0 });
        FighterAppearance sheet = (FighterAppearance)unit.Appearance!;
        TaskCompletionSource<IImage?> slow = new();
        IImage first = Substitute.For<IImage>();
        IImage last = Substitute.For<IImage>();
        Icons.ClearReceivedCalls();
        Icons.DrawHeadAsync(Arg.Any<UnitLook>()).Returns(slow.Task, Task.FromResult<IImage?>(last));

        sheet.Face = sheet.Face; // no change
        await Icons.DidNotReceive().DrawHeadAsync(Arg.Any<UnitLook>());
        sheet.Face = 11;
        sheet.Face = 12;
        slow.SetResult(first);

        await Icons.Received(2).DrawHeadAsync(Arg.Any<UnitLook>());
        unit.ListPicture.Should().Be(last, "a slow drawing of an older look comes too late");
    }

    [Fact]
    public async Task List_KeepsTheHeads_WhenTheSaveIsReadAgainAfterSaving()
    {
        Icons.DrawHeadAsync(Arg.Any<UnitLook>()).Returns(_ => Task.FromResult<IImage?>(Substitute.For<IImage>()));
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow changed = vm.Party.VisibleUnits.First(u => u.Appearance is FighterAppearance { Sex: 0 });
        ((FighterAppearance)changed.Appearance!).Face = 11;
        IImage?[] before = [.. vm.Party.VisibleUnits.Select(u => u.ListPicture)];
        Icons.ClearReceivedCalls();

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Party.VisibleUnits.Should().NotContain(changed, "the save was read again");
        vm.Party.VisibleUnits.Select(u => u.ListPicture).Should().Equal(before);
        await Icons.DidNotReceive().DrawHeadAsync(Arg.Any<UnitLook>());
    }

    [Fact]
    public async Task Appearance_IsChosenByPlace_ShownInThePreview_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = vm.Party.Units.First(u => u.InParty && u.Appearance is FighterAppearance { Sex: 0 });
        FighterAppearance sheet = (FighterAppearance)unit.Appearance!;
        vm.Party.SelectedUnit = unit;
        vm.Party.AppearanceTab.IsShown.Should().BeTrue();
        sheet.Icons.Should().Be(Icons, "the preview draws with it");

        sheet.Face = 11;
        sheet.HairHeader.Should().Be("Hair (0-8)");
        sheet.Hair = 99;
        sheet.Hair.Should().Be(8, "a number past the last style gives the last one");
        sheet.SkinColors[3].ChooseCommand.Execute(null);
        sheet.SkinColors.Should().HaveCount(7).And.ContainSingle(c => c.IsSelected).Which.Should().Be(sheet.SkinColors[3]);
        sheet.Sex = -1; // a drop-down says this while it changes owner
        sheet.CanHaveBeard.Should().BeTrue();
        sheet.Sex = 1;
        sheet.CanHaveBeard.Should().BeFalse();
        sheet.Look.Should().Be(unit.Unit.Look, "the preview shows it");

        vm.Editor.IsDirty.Should().BeTrue();
        Look chosen = unit.Unit.Look!;
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit.Look.Should().Be(chosen);
    }

    [Fact]
    public async Task Appearance_OfAHorse_IsItsCoat_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        UnitRow unit = vm.Party.Units.First(u => u.InParty && u.Appearance is HorseAppearance { IsWarHorse: true });
        HorseAppearance sheet = (HorseAppearance)unit.Appearance!;
        vm.Party.SelectedUnit = unit;
        vm.Party.AppearanceTab.IsShown.Should().BeTrue();

        sheet.Coats[2].ChooseCommand.Execute(null);
        sheet.Pattern = 0;
        sheet.HasPattern.Should().BeFalse();
        sheet.PatternColors.Should().HaveCount(13).And.NotContain(c => c.IsSelected);
        sheet.Pattern = 99;
        sheet.Pattern.Should().Be(8, "a number past the last picture gives the last one");
        sheet.PatternColors[4].ChooseCommand.Execute(null);
        (sheet.FaceMark, sheet.LegMark) = (4, 0);
        sheet.Coats.Should().ContainSingle(c => c.IsSelected).Which.Should().Be(sheet.Coats[2]);

        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Appearance!.Look.Should().Be(new HorseLook(false, 3, 8, 5, 4, 0));
    }

    [Fact]
    public async Task InjectionAndMutations_AreToggledOnTheirTiles_AndSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope);
        LycanthropySheet sheet = Fighter(vm, "Thierthert").Lycanthropy!;
        LycanthropyTile metabolic = sheet.Injections.Single(i => i.Name == "Metabolic Injection");
        metabolic.Description.Should().Contain("heal by 50%");

        sheet.Injections[0].ChooseCommand.Execute(null);
        metabolic.ChooseCommand.Execute(null);
        sheet.Injections.Where(i => i.IsSelected).Should().Equal(metabolic);
        sheet.Mutations.Single(m => m.Id == "PackValor").ChooseCommand.Execute(null);
        sheet.Mutations.Single(m => m.Id == "ChillingHowl").ChooseCommand.Execute(null);
        sheet.Mutations.Single(m => m.Id == "ChillingHowl").ChooseCommand.Execute(null);
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        sheet = Fighter(vm, "Thierthert").Lycanthropy!;
        sheet.Injections.Concat(sheet.Mutations).Where(i => i.IsSelected).Select(i => i.Id).Should().Equal("WerewolfMetabolic", "PackValor");
        sheet.Injections.Single(i => i.IsSelected).ChooseCommand.Execute(null);
        sheet.Injections.Should().NotContain(i => i.IsSelected, "a second click takes it away");
    }

    [Fact]
    public async Task Tab_StaysFromOneFighterToTheNext_AndOverASave_UnlessItHasNone()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope);
        PartyViewModel party = vm.Party;
        party.SelectedUnit = Fighter(vm, "Thierthert");
        party.SelectedTab = party.LycanthropyTab;
        party.SelectedUnit = party.VisibleUnits.First(u => u.Lycanthropy is not null && u != party.SelectedUnit);
        party.SelectedTab = null; // what the bar can write while it changes
        party.SelectedTab.Should().Be(party.LycanthropyTab);

        party.SelectedUnit.Xp++;
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        party.SelectedTab.Should().Be(party.LycanthropyTab);

        party.SelectedUnit = party.VisibleUnits.First(u => u.Lycanthropy is null);
        party.LycanthropyTab.IsShown.Should().BeFalse();
        party.SelectedTab.Should().Be(party.FighterTab);
    }

    [Fact]
    public async Task EveryFighter_HasAPictureBehindItsName()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope, await TestGame.LoadAsync());
        FighterScene.Of(Fighter(vm, "Thierthert").Unit).Should().Be(Scene.Night);
        FighterScene.Of(Fighter(vm, "Antras").Unit).Should().Be(Scene.WalledTown);
        FighterScene.Of(Fighter(vm, "Cheval").Unit).Should().Be(Scene.Farm);
        FighterScene.Of(Fighter(vm, "Poney").Unit).Should().Be(Scene.Farm);

        UnitRow fighter = Fighter(vm, "Thierthert");
        List<string?> changed = [];
        fighter.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        fighter.Lycanthropy!.Forms[0].ChooseCommand.Execute(null);
        FighterScene.Of(fighter.Unit).Should().Be(Scene.Cliff, "a cured fighter gets the picture of its class");
        changed.Should().Contain(nameof(UnitRow.Scenery));
    }

    [Fact]
    public async Task Sheet_ShowsAttributeTotals_AndEditingThemSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = Party(vm);
        AttributeRow strength = unit.Attributes.First(a => a.Key == "Strength");
        int before = strength.Total;
        before.Should().Be(5 + unit.Unit.Upgrades.Where(u => u.Attribute == "Strength").Sum(u => u.Value));
        unit.XpText.Should().Contain("XP to level");
        vm.Editor.IsDirty.Should().BeFalse();

        strength.Total = before + 3;
        unit.Xp = 77;

        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Unit back = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit;
        (5 + back.Upgrades.Where(u => u.Attribute == "Strength").Sum(u => u.Value)).Should().Be(before + 3);
        back.Xp.Should().Be(77);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Traits_AddRemoveAndConflicts()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = Party(vm);
        TraitRow first = unit.Traits.Rows[0];
        int count = unit.Traits.Rows.Count;
        PickTrait(unit, null);
        unit.Traits.AddCommand.Execute(null);
        unit.Traits.Rows.Should().HaveCount(count, "the picker was cancelled");
        vm.Editor.IsDirty.Should().BeFalse();

        first.RemoveCommand.Execute(null);
        PickTrait(unit, "Strong");
        unit.Traits.AddCommand.Execute(null);
        PickTrait(unit, "Sickly");
        unit.Traits.AddCommand.Execute(null);

        unit.Traits.Rows[^1].Kind.Should().Be("Strong");
        unit.Traits.Message.Should().NotBeNull();
        unit.Traits.Rows.Count.Should().Be(count);
        vm.Editor.IsDirty.Should().BeTrue();

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        UnitRow after = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid);
        after.Traits.Rows.Should().Contain(t => t.Kind == "Strong" && t.Name == "Strong");
        after.Traits.Rows.Should().NotContain(t => t.Kind == first.Kind);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Trait_LevelAndXp_StayInRange_AndSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = Party(vm);
        TraitRow trait = unit.Traits.Rows[0];

        trait.Level = trait.Level;
        trait.Xp = trait.Xp;
        vm.Editor.IsDirty.Should().BeFalse("nothing changed");
        trait.Level = 99;
        trait.Xp = -5;
        (trait.Level, trait.Xp).Should().Be((20, 0));
        trait.Xp = 42;
        vm.Editor.IsDirty.Should().BeTrue();
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        TraitRow back = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Traits.Rows.Single(t => t.Kind == trait.Kind);
        (back.Level, back.Xp).Should().Be((20, 42));
    }

    [Fact]
    public async Task WarHorseTrait_LevelsFrom1To4_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Lycanthrope);
        UnitRow horse = vm.Party.Units.First(u => u.Traits.Rows.Any(t => t.Kind == "HorseCharismatic"));
        TraitRow trait = horse.Traits.Rows.Single(t => t.Kind == "HorseCharismatic");
        (trait.HasLevel, trait.HasXp, trait.MinLevel, trait.MaxLevel, trait.Level).Should().Be((true, false, 1, 4, 1));

        trait.Level = 99;

        (trait.Level, trait.Trait.Level).Should().Be((4, 3));
        trait.Description.Should().Contain("20%");
        trait.Trait.Invoking(t => t.Level = 4).Should().Throw<ArgumentOutOfRangeException>();
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == horse.Unit.Uid).Traits.Rows.Single(t => t.Kind == trait.Kind).Trait.Level.Should().Be(3);
    }

    [Fact]
    public async Task AddTrait_OffersHorseTraitsToWarHorsesOnly_AndKeepsTheSavedOnes()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        UnitRow horse = vm.Party.Units.First(u => u.Traits.Rows.Any(t => t.Kind == "ToughLeather"));
        UnitRow pony = vm.Party.Units.First(u => u.Unit.ClassId == "Pony" && u.Traits.Rows.Any(t => t.Kind == "Legendary"));
        UnitRow fighter = vm.Party.Units.First(u => u.Unit.InParty && u.Unit.Skills is not null && !u.Unit.IsMount && u != pony);

        horse.Traits.Choices.Should().HaveCount(38).And.OnlyContain(t => t.HorseOnly);
        pony.Traits.Choices.Should().Contain(t => t.Id == "Strong").And.NotContain(t => t.HorseOnly);
        fighter.Traits.Choices.Should().Contain(t => t.Id == "Strong").And.NotContain(t => t.HorseOnly);
        horse.Unit.Traits.WhyNotAdd(fighter.Traits.Choices.First(t => t.Id == "Strong")).Should().Contain("war horse");
        fighter.Unit.Traits.WhyNotAdd(horse.Traits.Choices[0]).Should().Contain("war horse");

        pony.Traits.Rows.Single(t => t.Kind == "Legendary").Level = 4;
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == pony.Unit.Uid).Traits.Rows.Single(t => t.Kind == "Legendary").Level.Should().Be(4);
    }

    [Fact]
    public async Task Trait_TheRestOfTheSaveNeeds_Stays_AndTheSheetSaysWhy()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = vm.Party.Units.First(u => u.Traits.Rows.Any(t => t.Trait.IsPinned));
        TraitRow pinned = unit.Traits.Rows.First(t => t.Trait.IsPinned);

        pinned.RemoveCommand.Execute(null);

        unit.Traits.Message.Should().Contain("cannot be removed");
        unit.Traits.Rows.Should().Contain(pinned);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    private void PickTrait(UnitRow unit, string? id) =>
        Dialogs.PickTraitAsync(Arg.Any<AddTraitViewModel>()).Returns(id is null ? null : unit.Traits.Choices.First(t => t.Id == id));

    [Fact]
    public async Task Wage_AndAptitudePoints_AreEditedFromTheSheet_AndSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = vm.Party.Units.First(u => u.HasSalary && !u.Unit.Traits.Any(t => t.Kind == "Volunteer"));

        unit.Salary = 0;
        unit.PaidSalaryText.Should().Be("Unpaid", "a wage of 0 is not paid at all");
        unit.Salary = Unit.MaxSalary + 1;
        unit.Salary.Should().Be(Unit.MaxSalary);
        unit.Salary = 2;
        unit.PaidSalaryText.Should().Be($"{unit.Unit.PaidSalary} in game").And.NotBe("2 in game", "the game adds to the wage with the level");
        unit.Points = -1;
        unit.Points.Should().Be(0);
        unit.Points = 3;

        await vm.Editor.SaveCommand.ExecuteAsync(null);
        Unit back = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit;
        (back.Salary, back.AptitudePoints).Should().Be((2, 3));
    }
}
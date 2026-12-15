using Wortoles.App.Pages.Party;
using Wortoles.App.Shell;
using Wortoles.Domain.Units;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Party;

public sealed class PartySheetTests : MainViewModelTestBase
{
    [Fact]
    public async Task Professions_TheCurrentComesFirst_NotAmongTheTraits_AndEditingThemSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = vm.Party.Units.First(u => u.InParty && u.Jobs.Count >= 2);
        JobRow current = unit.Jobs[0];
        current.IsCurrent.Should().BeTrue();
        unit.Jobs.Skip(1).Should().OnlyContain(j => !j.IsCurrent);
        unit.Traits.Should().NotContain(t => t.Trait == unit.Unit.Job, "it is edited under Professions");

        current.Level = 99;
        current.Xp = 42;
        unit.Jobs[1].Xp = 5;

        current.Level.Should().Be(5, "the level stops at the game's highest");
        unit.Jobs[1].Xp.Should().Be(0, "only the current profession keeps XP");
        vm.IsDirty.Should().BeTrue();
        await vm.SaveCommand.ExecuteAsync(null);
        Unit back = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit;
        (back.Job!.Level, back.Job.Xp).Should().Be((5, 42));
    }

    [Fact]
    public async Task Professions_AreNotOfferedAsTraits_AndChangingOneSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = vm.Party.Units.First(u => u.InParty && u.Jobs.Count >= 2);
        unit.TraitChoices.Should().NotContain(t => t.IsJob);
        unit.JobChoices.Should().OnlyContain(t => t.IsJob).And.NotBeEmpty();
        string next = unit.Jobs[1].Name;
        Dialogs.PickTraitAsync(Arg.Any<AddTraitViewModel>()).Returns(unit.JobChoices.First(t => t.Name == next));

        await unit.ChangeJobCommand.ExecuteAsync(null);

        unit.Jobs[0].Name.Should().Be(next);
        unit.JobText.Should().Be($"Current: {next}");
        unit.Traits.Should().NotContain(t => t.Trait == unit.Unit.Job);
        await vm.SaveCommand.ExecuteAsync(null);
        vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit.Job!.Name.Should().Be(next);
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
        vm.IsDirty.Should().BeFalse();

        strength.Total = before + 3;
        unit.Xp = 77;

        vm.IsDirty.Should().BeTrue();
        await vm.SaveCommand.ExecuteAsync(null);
        Unit back = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid).Unit;
        (5 + back.Upgrades.Where(u => u.Attribute == "Strength").Sum(u => u.Value)).Should().Be(before + 3);
        back.Xp.Should().Be(77);
        vm.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task Traits_AddRemoveAndConflicts()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers, TestDoubles.FakeGame());
        UnitRow unit = Party(vm);
        TraitRow first = unit.Traits[0];
        int count = unit.Traits.Count;
        PickTrait(unit, null);
        unit.AddTraitCommand.Execute(null);
        unit.Traits.Should().HaveCount(count, "the picker was cancelled");
        vm.IsDirty.Should().BeFalse();

        first.RemoveCommand.Execute(null);
        PickTrait(unit, "Strong");
        unit.AddTraitCommand.Execute(null);
        PickTrait(unit, "Sickly");
        unit.AddTraitCommand.Execute(null);

        unit.Traits[^1].Kind.Should().Be("Strong");
        unit.TraitMessage.Should().NotBeNull();
        unit.Traits.Count.Should().Be(count);
        vm.IsDirty.Should().BeTrue();

        await vm.SaveCommand.ExecuteAsync(null);

        UnitRow after = vm.Party.Units.First(u => u.Unit.Uid == unit.Unit.Uid);
        after.Traits.Should().Contain(t => t.Kind == "Strong" && t.Name == "Strong");
        after.Traits.Should().NotContain(t => t.Kind == first.Kind);
        vm.IsDirty.Should().BeFalse();
    }

    private void PickTrait(UnitRow unit, string? id) =>
        Dialogs.PickTraitAsync(Arg.Any<AddTraitViewModel>()).Returns(id is null ? null : unit.TraitChoices.First(t => t.Id == id));
}
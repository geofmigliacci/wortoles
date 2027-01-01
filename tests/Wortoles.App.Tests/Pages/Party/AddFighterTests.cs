using Wortoles.App.Pages.Party;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Party;

public class AddFighterTests : MainViewModelTestBase
{
    [Fact]
    public async Task AddFighter_ShowsTheNewcomer_AndSavesIt()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        int before = vm.Party.FighterCount;
        Pick("Hunter", name: "Robin", sex: 1);

        await vm.Party.AddFighterCommand.ExecuteAsync(null);

        vm.Editor.IsDirty.Should().BeTrue();
        vm.Party.FighterCount.Should().Be(before + 1);
        vm.Party.VisibleUnits.Last().Should().Be(vm.Party.SelectedUnit);
        (vm.Party.SelectedUnit!.Display, vm.Party.SelectedUnit.ClassName, vm.Party.SelectedUnit.Level).Should().Be(("Robin", "Hunter", 1));
        vm.Party.SelectedUnit.Level = 4;
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Editor.IsDirty.Should().BeFalse();
        UnitRow back = vm.Party.VisibleUnits.Single(u => u.Display == "Robin");
        (back.ClassName, back.Level).Should().Be(("Hunter", 4));
    }

    [Fact]
    public async Task AddFighter_WithoutAName_TakesTheClassName()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        Pick("Bear");

        await vm.Party.AddFighterCommand.ExecuteAsync(null);

        vm.Party.SelectedUnit!.Display.Should().Be(vm.Party.SelectedUnit.ClassName);
    }

    [Fact]
    public async Task AddFighter_Cancelled_ChangesNothing()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        int before = vm.Party.UnitCount;

        await vm.Party.AddFighterCommand.ExecuteAsync(null);

        vm.Party.UnitCount.Should().Be(before);
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public async Task RemoveFighter_AsksFirst_ThenSelectsTheNextOne_AndSaves()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        string[] names = [.. vm.Party.VisibleUnits.Select(u => u.Display)];
        vm.Party.SelectedUnit = vm.Party.VisibleUnits.ElementAt(1);

        await vm.Party.RemoveFighterCommand.ExecuteAsync(null); // the dialog answers no
        vm.Editor.IsDirty.Should().BeFalse();

        Dialogs.ConfirmRemoveFighterAsync(names[1]).Returns(true);
        await vm.Party.RemoveFighterCommand.ExecuteAsync(null);
        vm.Editor.IsDirty.Should().BeTrue();
        vm.Party.SelectedUnit!.Display.Should().Be(names[2]);
        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Editor.IsDirty.Should().BeFalse();
        vm.Party.VisibleUnits.Select(u => u.Display).Should().Equal(names.Where((_, i) => i != 1));
    }

    [Fact]
    public async Task RemoveFighter_OfAHorseSomeoneRides_SaysWhy_WithoutAsking()
    {
        MainViewModel vm = await OpenAsync(Fixtures.Cavalier);
        string? failure = null;
        vm.Party.Failed += why => failure = why;
        vm.Party.SelectedUnit = vm.Party.VisibleUnits.Single(u => u.Unit.Kind == "WarHorse");

        await vm.Party.RemoveFighterCommand.ExecuteAsync(null);

        failure.Should().Contain("rides");
        await Dialogs.DidNotReceive().ConfirmRemoveFighterAsync(Arg.Any<string>());
        vm.Editor.IsDirty.Should().BeFalse();
    }

    [Fact]
    public void Choices_NameTheStartingSkills_AndTheContentTheyNeed()
    {
        AddFighterViewModel dialog = new(TestGame.Data, Icons);

        dialog.Selected = dialog.Results.First(c => c.Class.Content is null);
        dialog.Description.Should().StartWith("Skills: ").And.NotContain("content");
        dialog.Selected = dialog.Results.First(c => c.Class.Content is not null);
        dialog.Description.Should().Contain("only add it if your game has it");
    }

    [Fact]
    public void Name_FollowsTheRenameRules_AndCanBeLeftEmpty()
    {
        AddFighterViewModel dialog = new(TestGame.Data, Icons) { Name = "Robin" };
        dialog.CanAdd.Should().BeFalse("no class is selected");
        dialog.Selected = dialog.Results.First();
        dialog.CanAdd.Should().BeTrue();

        dialog.Name = "Dr. Bob";
        (dialog.CanAdd, dialog.NameProblem).Should().Be((false, "Wartales does not allow . in a name."));
        dialog.Name = "  ";
        (dialog.CanAdd, dialog.NameProblem).Should().Be((true, null));
    }

    [Fact]
    public void Search_FindsByNameAndByGroup()
    {
        AddFighterViewModel dialog = new(TestGame.Data, Icons);
        int all = dialog.Results.Count();

        dialog.Search = "animal";
        dialog.Results.Should().Contain(c => c.Class.Id == "Wolf").And.NotContain(c => c.Class.Id == "Swordman");
        dialog.Search = "bear";
        dialog.Results.Should().Contain(c => c.Class.Id == "BearFierce").And.HaveCountLessThan(all);
    }

    private void Pick(string kind, string name = "", int sex = 0) => Dialogs.PickFighterAsync(Arg.Any<AddFighterViewModel>()).Returns(call =>
    {
        AddFighterViewModel dialog = call.Arg<AddFighterViewModel>();
        dialog.Selected = dialog.Results.First(c => c.Class.Id == kind);
        dialog.Name = name;
        dialog.Sex = sex;
        return true;
    });
}
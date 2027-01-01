using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;

using FluentAvalonia.UI.Controls;

using Wortoles.App.Pages.Party;
using Wortoles.App.Shell;
using Wortoles.Domain.Units;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Pages.Party;

/// <summary>Shows the real page in a window without a screen, for what the view models alone cannot show.</summary>
[CollectionDefinition(nameof(PartyViewTests), DisableParallelization = true)] // another test that makes a brush would take the UI thread
[Collection(nameof(PartyViewTests))]
public class PartyViewTests : MainViewModelTestBase
{
    /// <summary>One for all tests: Avalonia keeps the thread of the first, and a second one can fail to start.</summary>
    internal static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(App));

    /// <summary>From each fighter to each other, and back.</summary>
    private static readonly int[] Order = [0, 1, 0, 2, 0, 2, 1, 2, 1, 0];

    /// <summary>The boxes are kept from one fighter to the next: a lower limit must not cut the number of the one before.</summary>
    [Fact]
    public async Task SwitchingFighters_WithOtherLimits_ChangesNobodysLook()
    {
        await Session.Dispatch(async () =>
        {
            MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
            UnitRow[] rows = [.. vm.Party.Units.Where(u => u.InParty && u.Appearance is FighterAppearance { Sex: 0 }).Take(3)];
            FighterAppearance[] sheets = [.. rows.Select(r => (FighterAppearance)r.Appearance!)];
            (sheets[0].Face, sheets[0].Hair, sheets[0].Beard) = (18, 29, 21);
            (sheets[1].Face, sheets[1].Hair, sheets[1].Beard) = (11, 8, 21);
            sheets[2].Sex = 1; // a woman has two faces more, and no beard
            (sheets[2].Face, sheets[2].Hair) = (19, 29);
            Look[] looks = [.. sheets.Select(s => s.Look)];

            Window window = new() { Width = 1280, Height = 1000, Content = new PartyView { DataContext = vm.Party } };
            window.Show();
            vm.Party.SelectedUnit = rows[0];
            vm.Party.SelectedTab = vm.Party.AppearanceTab;
            foreach (int next in Order)
            {
                vm.Party.SelectedUnit = rows[next];
                Dispatcher.UIThread.RunJobs();

                sheets.Select(s => s.Look).Should().Equal(looks);
                FANumberBox hair = window.GetVisualDescendants().OfType<FANumberBox>().Single(b => b.IsEffectivelyVisible && b.Header is string h && h.StartsWith("Hair", StringComparison.Ordinal));
                (hair.Value, hair.Maximum).Should().Be((sheets[next].Hair, sheets[next].HairMaximum), "the up arrow is off at the last style");
            }

            window.Close();
            return true;
        }, CancellationToken.None);
    }

    /// <summary>Saving reads every fighter again: neither another fighter nor another tab may show on the way.</summary>
    [Fact]
    public async Task Saving_KeepsThePreviewAndTheTab()
    {
        await Session.Dispatch(async () =>
        {
            MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
            Window window = new() { Width = 1280, Height = 1000, Content = new PartyView { DataContext = vm.Party } };
            window.Show();
            UnitRow selected = vm.Party.VisibleUnits.Last(u => u.Appearance is FighterAppearance { Sex: 0 });
            vm.Party.SelectedUnit = selected;
            vm.Party.SelectedTab = vm.Party.AppearanceTab;
            ((FighterAppearance)selected.Appearance!).Face = 11;
            Dispatcher.UIThread.RunJobs();
            await Icons.Received().DrawPortraitAsync(selected.Appearance.Look, 0);
            Icons.ClearReceivedCalls();
            List<string> tabs = [];
            vm.Party.FighterTab.PropertyChanged += (_, e) => tabs.Add(e.PropertyName!);
            vm.Party.AppearanceTab.PropertyChanged += (_, e) => tabs.Add(e.PropertyName!);

            await vm.Editor.SaveCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();

            vm.Party.SelectedUnit.Should().NotBe(selected, "the save was read again");
            vm.Party.SelectedUnit!.Appearance!.Look.Should().Be(selected.Appearance.Look);
            await Icons.DidNotReceive().DrawPortraitAsync(Arg.Any<UnitLook>(), Arg.Any<float>());
            tabs.Should().BeEmpty("the line under the tabs would slide away and back");
            vm.Party.SelectedTab.Should().Be(vm.Party.AppearanceTab);

            await vm.Launcher.OpenAsync(SavePath);
            vm.Party.SelectedUnit.Should().Be(vm.Party.VisibleUnits.First());
            vm.Party.SelectedTab.Should().Be(vm.Party.FighterTab, "a save just opened starts at the beginning");
            window.Close();
            return true;
        }, CancellationToken.None);
    }
}
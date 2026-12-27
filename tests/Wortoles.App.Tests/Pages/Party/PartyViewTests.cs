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
public class PartyViewTests : MainViewModelTestBase
{
    /// <summary>From each fighter to each other, and back.</summary>
    private static readonly int[] Order = [0, 1, 0, 2, 0, 2, 1, 2, 1, 0];

    /// <summary>The boxes are kept from one fighter to the next: a lower limit must not cut the number of the one before.</summary>
    [Fact]
    public async Task SwitchingFighters_WithOtherLimits_ChangesNobodysLook()
    {
        using HeadlessUnitTestSession session = HeadlessUnitTestSession.StartNew(typeof(App));
        await session.Dispatch(async () =>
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
}
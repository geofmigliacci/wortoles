using FluentAvalonia.UI.Controls;

using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData;

namespace Wortoles.App.Tests.Services;

public class ServiceTests
{
    [Fact]
    public async Task Notify_ToastsAndFades_ButReportOnlySetsTheFooter()
    {
        NotificationViewModel n = new() { ToastTime = TimeSpan.FromMilliseconds(20) };

        n.Report("quiet", FAInfoBarSeverity.Informational);
        n.Status.Should().Be("quiet");
        n.HasToast.Should().BeFalse();

        n.Notify("done", FAInfoBarSeverity.Success);
        n.Toast.Should().Be("done");
        await FadedAsync(n);
        n.HasToast.Should().BeFalse("a success toast fades");

        n.Notify("broken", FAInfoBarSeverity.Error);
        await Task.Delay(150);
        n.HasToast.Should().BeTrue("an error stays until dismissed");
        n.DismissToastCommand.Execute(null);
        n.HasToast.Should().BeFalse();

        n.Notify("restored", FAInfoBarSeverity.Success, stays: true);
        await Task.Delay(150);
        n.HasToast.Should().BeTrue("a toast that stays outlives the fade");
    }

    [Fact]
    public async Task Notify_WithAFolder_StaysTwiceAsLong_ThenFades()
    {
        NotificationViewModel n = new() { ToastTime = TimeSpan.FromMilliseconds(400) };

        n.Notify("saved", FAInfoBarSeverity.Success, folder: "backups");

        await Task.Delay(550);
        n.HasToast.Should().BeTrue();
        await FadedAsync(n);
        n.HasToast.Should().BeFalse();
    }

    [Fact]
    public async Task PreloadAsync_DecodesEachSheetOnce()
    {
        IconRef a = new("ui/a.png", 0, 0, 32, 32);
        IconRef b = new("ui/b.png", 0, 0, 32, 32);
        IGameData data = Substitute.For<IGameData>();
        data.ReadAtlas(Arg.Any<string>()).Returns((byte[]?)null);
        GameCatalog game = new()
        {
            Items = [new Item("Sword1", "Sword", "Sword", a, 1, 3, null, null), new Item("Sword2", "Sword", "Sword", new IconRef("ui/a.png", 32, 0, 32, 32), 1, 3, null, null)],
            Classes = [new UnitClass("Brute", "Brute", 0, "Mace", 2, [("Taunt", 0)])],
            Skills = [new Skill("Taunt", "Taunt", null, b)],
            Ways = [new Way("PathMight", "Might", null, a, [], [], [])],
        };
        ItemIconProvider icons = new(data);

        await icons.PreloadAsync(game);
        await icons.PreloadAsync(game);

        data.Received(1).ReadAtlas("ui/a.png");
        data.Received(1).ReadAtlas("ui/b.png");
    }

    /// <summary>Waits until the toast is gone, up to 5 s: a slow CI runner fades late, not never.</summary>
    private static async Task FadedAsync(NotificationViewModel n)
    {
        for (int i = 0; i < 50 && n.HasToast; i++)
        {
            await Task.Delay(100);
        }
    }
}
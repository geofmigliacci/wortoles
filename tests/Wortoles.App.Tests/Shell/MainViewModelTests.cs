using FluentAvalonia.UI.Controls;

using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Saves;
using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Domain;
using Wortoles.Domain.Players;
using Wortoles.Format.Haxe;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;
using Wortoles.Infrastructure.Stores;
using Wortoles.Infrastructure.Tests;

namespace Wortoles.App.Tests.Shell;

public sealed class MainViewModelTests : MainViewModelTestBase
{
    [Fact]
    public async Task ReportUnexpected_ReturnsTheAnswer_AndAsksOnceAtATime()
    {
        TaskCompletionSource<bool> answer = new();
        Dialogs.ConfirmExitAsync(Arg.Any<string>()).Returns(answer.Task);
        MainViewModel vm = Create();

        Task<bool> first = vm.ReportUnexpectedAsync(new InvalidOperationException("boom"));
        bool second = await vm.ReportUnexpectedAsync(new InvalidOperationException("again"));
        answer.SetResult(true);

        (await first).Should().BeTrue();
        second.Should().BeFalse();
        await Dialogs.Received(1).ConfirmExitAsync(Arg.Is<string>(m => m.Contains("boom") && m.Contains(AppLog.Folder)));
    }

    [Fact]
    public async Task ReportUnexpected_ContinuesWithAToast_WhenTheDialogFails()
    {
        Dialogs.ConfirmExitAsync(Arg.Any<string>()).Returns(Task.FromException<bool>(new InvalidOperationException("no window")));
        MainViewModel vm = Create();

        bool exit = await vm.ReportUnexpectedAsync(new InvalidOperationException("boom"));

        exit.Should().BeFalse();
        vm.Notifications.Toast.Should().Contain("boom");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
    }

    [Fact]
    public async Task Open_WithoutTheGame_SaysSo_AndStaysOnTheLauncher()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create(saves: Fixtures.Service(new GameDataService(TestDoubles.NoGame())));

        await vm.OpenAsync(SavePath);

        vm.IsLoaded.Should().BeFalse();
        vm.Notifications.Toast.Should().Contain("Wartales was not found");
    }

    [Fact]
    public async Task Open_ReportsTheDirtyStateOnce_ButEditsAfterwardsStillCount()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create();
        int notified = 0;
        vm.PropertyChanged += (_, e) => notified += e.PropertyName == nameof(MainViewModel.IsDirty) ? 1 : 0;

        await vm.OpenAsync(SavePath);
        notified.Should().Be(1, "filling the pages is not an edit, and each notice re-walks every row");

        AddGold(vm);
        notified.Should().BeGreaterThan(1);
        vm.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task WindowTitle_NamesTheSave_AndStarsUnsavedEdits()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create();
        vm.WindowTitle.Should().Be("Wortoles");

        await vm.OpenAsync(SavePath);
        string name = vm.CurrentSummary!.GameName;
        vm.WindowTitle.Should().Be($"{name} – Wortoles");

        AddGold(vm);
        vm.WindowTitle.Should().Be($"{name}* – Wortoles");
    }

    [Fact]
    public async Task Open_ClearsTheBusyFlag_AndToastsTheFailure_WhenTheSaveCannotBeRead()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        vm.IsBusy.Should().BeFalse();
        vm.IsLoaded.Should().BeTrue();
        vm.Notifications.HasToast.Should().BeFalse();

        await vm.OpenAsync(Path.Combine(ScratchDir, "missing.dat"));

        vm.IsBusy.Should().BeFalse();
        vm.IsLoaded.Should().BeFalse();
        vm.Notifications.Status.Should().StartWith("Open failed");
        vm.Notifications.Toast.Should().StartWith("Open failed");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
    }

    [Fact]
    public async Task Open_SelectsTheFirstFighter()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);

        vm.Party.SelectedUnit.Should().NotBeNull().And.BeSameAs(vm.Party.VisibleUnits.First());
        vm.IsDirty.Should().BeFalse("selecting a fighter is not an edit");
    }

    [Fact]
    public async Task Save_KeepsTheTab_TheFighterAndTheChestPlayer_UnlikeOpening()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        UnitRow unit = vm.Party.Units[^1];
        vm.Party.SelectedUnit = unit;
        Player other = vm.Chest.Players[1];
        vm.Chest.SelectedPlayer = other;
        vm.PageIndex = 2;
        AddGold(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        vm.IsDirty.Should().BeFalse("the save was re-read");
        vm.PageIndex.Should().Be(2);
        vm.Party.SelectedUnit.Should().NotBeNull().And.NotBeSameAs(unit);
        vm.Party.SelectedUnit!.Unit.Uid.Should().Be(unit.Unit.Uid);
        vm.Chest.SelectedPlayer!.PlayerUid.Should().Be(other.PlayerUid);

        await vm.OpenAsync(SavePath);
        vm.PageIndex.Should().Be(0, "opening a save starts on the first tab");
    }

    [Fact]
    public async Task Open_ShowsTheEditorOnlyOnceTheUnitsAreResolved_AndSelectsTheSaveRow()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create(TestDoubles.FakeGame());
        (vm.IsLauncher, vm.IsLoaded).Should().Be((true, false));
        bool shownEarly = false;
        vm.Party.Units.CollectionChanged += (_, _) => shownEarly |= vm.IsLoaded;
        SaveRow row = new(new SaveSummaryReader(new HaxeSerializer()).Read(SavePath)!);
        vm.Saves.Add(row);

        Task opening = vm.OpenAsync(SavePath);
        vm.IsBusy.Should().BeTrue("the launcher shows the row loader while the save is read");
        await opening;

        shownEarly.Should().BeFalse();
        vm.SelectedSave.Should().Be(row);
        row.IsOpening.Should().BeFalse("only while the save is read");
        (vm.IsBusy, vm.IsLoaded, vm.IsLauncher, vm.IsDirty).Should().Be((false, true, false, false));
        vm.Party.Units.Should().OnlyContain(u => u.MaxLevel == 15, "the editor is shown after the units were resolved");
    }

    [Fact]
    public async Task Save_WhileTheGameRuns_WarnsAndWritesNothing()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create(gameRunning: true);
        await vm.OpenAsync(SavePath);
        AddGold(vm);
        byte[] before = await File.ReadAllBytesAsync(SavePath);

        await vm.SaveCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Contain("Close Wartales");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Warning);
        (await File.ReadAllBytesAsync(SavePath)).Should().Equal(before);
        vm.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task Save_WhenTheWriteFails_ReportsItAndKeepsTheEdits()
    {
        Use(Fixtures.ThreePlayers);
        SaveService real = Fixtures.Service();
        ISaveService failing = Substitute.For<ISaveService>();
        failing.OpenAsync(Arg.Any<string>()).Returns(call => real.OpenAsync(call.Arg<string>()));
        failing.When(s => s.Save(Arg.Any<string>(), Arg.Any<SaveDocument>())).Throw(new IOException("disk full"));
        MainViewModel vm = Create(saves: failing);
        await vm.OpenAsync(SavePath);
        AddGold(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Be("Save failed: disk full");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
        vm.IsDirty.Should().BeTrue();
        vm.IsLoaded.Should().BeTrue();
    }

    [Fact]
    public async Task Save_WhenTheWrittenSaveCannotBeReadAgain_SaysSo_AndGoesBackToTheLauncher()
    {
        Use(Fixtures.ThreePlayers);
        SaveService real = Fixtures.Service();
        ISaveService saves = Substitute.For<ISaveService>();
        saves.OpenAsync(Arg.Any<string>()).Returns(call => real.OpenAsync(call.Arg<string>()), _ => throw new IOException("drive gone"));
        MainViewModel vm = Create(saves: saves);
        await vm.OpenAsync(SavePath);
        AddGold(vm);

        await vm.SaveCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Be("Open failed: drive gone");
        (vm.IsLoaded, vm.IsBusy).Should().Be((false, false));
    }

    [Fact]
    public async Task Save_WhileWriting_IsBusy_AndLetsNothingElseStart()
    {
        Use(Fixtures.ThreePlayers);
        SaveService real = Fixtures.Service();
        using ManualResetEventSlim release = new();
        ISaveService slow = Substitute.For<ISaveService>();
        slow.OpenAsync(Arg.Any<string>()).Returns(call => real.OpenAsync(call.Arg<string>()));
        slow.When(s => s.Save(Arg.Any<string>(), Arg.Any<SaveDocument>())).Do(call =>
        {
            release.Wait();
            real.Save(call.Arg<string>(), call.Arg<SaveDocument>());
        });
        MainViewModel vm = Create(saves: slow);
        await vm.OpenAsync(SavePath);
        AddGold(vm);

        Task saving = vm.SaveCommand.ExecuteAsync(null);

        vm.IsBusy.Should().BeTrue();
        vm.SaveCommand.CanExecute(null).Should().BeFalse();
        vm.CloseCommand.CanExecute(null).Should().BeFalse();
        (await vm.CanLeaveAsync()).Should().BeFalse("the window must not close in the middle of a write");

        release.Set();
        await saving;

        (vm.IsBusy, vm.IsDirty).Should().Be((false, false));
        vm.SaveCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task OpenAnother_AnsweredSave_WritesTheFirst_AndEndsOnTheSecond()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        ResourceRow gold = vm.Wallet.Resources.First(r => r.Kind == "Gold");
        int count = gold.Count + 7;
        gold.Count = count;
        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Save);
        using TempSave other = new(Fixtures.ThreePlayers);

        await vm.OpenAsync(other.Path);

        (vm.CurrentPath, vm.IsDirty, vm.IsBusy).Should().Be((other.Path, false, false));
        Saved().Campaign.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(count);
    }

    [Fact]
    public async Task Close_AsksOnlyWhenDirty_AndDoesWhatIsAnswered()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        await vm.CloseCommand.ExecuteAsync(null);
        await Dialogs.DidNotReceive().ConfirmDiscardAsync();
        vm.IsLoaded.Should().BeFalse();

        await vm.OpenAsync(SavePath);
        AddGold(vm);
        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Cancel);
        await vm.CloseCommand.ExecuteAsync(null);
        (vm.IsLoaded, vm.IsDirty).Should().Be((true, true));

        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Discard);
        await vm.CloseCommand.ExecuteAsync(null);
        vm.IsLoaded.Should().BeFalse();
        vm.Party.Units.Should().BeEmpty();
        vm.Wallet.Resources.Should().BeEmpty();
        vm.CurrentPath.Should().BeNull();

        await vm.OpenAsync(SavePath);
        ResourceRow gold = vm.Wallet.Resources.First(r => r.Kind == "Gold");
        int count = gold.Count + 7;
        gold.Count = count;
        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Save);
        await vm.CloseCommand.ExecuteAsync(null);
        vm.IsLoaded.Should().BeFalse();
        Saved().Campaign.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(count);
    }

    [Fact]
    public async Task GameRunning_WarnsInTheEditor_AndOnlySaveAndRestoreAreBlocked()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel running = Create(gameRunning: true);
        running.IsGameRunning.Should().BeTrue();
        running.ShowGameWarning.Should().BeFalse("the warning is for the editor, not the launcher");

        await running.OpenAsync(SavePath);

        running.ShowGameWarning.Should().BeTrue();
        running.SaveCommand.CanExecute(null).Should().BeFalse();
        running.RestoreBackupCommand.CanExecute(null).Should().BeFalse();
        running.CloseCommand.CanExecute(null).Should().BeTrue();

        MainViewModel idle = Create();
        await idle.OpenAsync(SavePath);
        idle.ShowGameWarning.Should().BeFalse();
        idle.SaveCommand.CanExecute(null).Should().BeTrue();
        idle.RestoreBackupCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task FrenchTexts_WarnInTheEditor_OnlyWhenTheEnglishOnesAreMissing()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel french = Create(new GameCatalog { Language = "fr" });
        french.ShowFrenchWarning.Should().BeFalse("the warning is for the editor, not the launcher");

        await french.OpenAsync(SavePath);

        french.ShowFrenchWarning.Should().BeTrue();

        MainViewModel english = Create();
        await english.OpenAsync(SavePath);
        english.ShowFrenchWarning.Should().BeFalse();
    }

    [Fact]
    public void About_NamesTheInstalledGame_AndOnlyTheAppOtherwise()
    {
        Use(Fixtures.ThreePlayers);
        Create().About.Should().Be($"Wortoles {AppInfo.Version}");

        Installed.Find().Returns(new InstalledGame("1.0.49997", GameStore.Steam, "27409922"));
        Create().About.Should().Be($"Wartales 1.0.49997 · build 27409922 (Steam) · Wortoles {AppInfo.Version}");
    }

    [Fact]
    public async Task CopyDiagnostics_PutsOnlyVersionsOnTheClipboard()
    {
        Use(Fixtures.ThreePlayers);
        Installed.Find().Returns(new InstalledGame("1.0.49997", GameStore.Steam, "27409922"));
        MainViewModel vm = Create();
        await vm.OpenAsync(SavePath);
        string? copied = null;
        _ = Dialogs.CopyTextAsync(Arg.Do<string>(t => copied = t));

        await vm.CopyDiagnosticsCommand.ExecuteAsync(null);

        copied.Should().StartWith($"Wortoles {AppInfo.Version}").And.Contain("Wartales 1.0.49997").And.Contain("Store: Steam");
        copied.Should().NotContain(vm.CurrentSummary!.GameName).And.NotContain(ScratchDir);
    }

    [Fact]
    public async Task RestoreBackup_PutsTheOlderSaveBack_AndReloadsIt()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        int before = vm.Wallet.Resources.First(r => r.Kind == "Gold").Count;
        vm.Wallet.Resources.First(r => r.Kind == "Gold").Count = before + 7;
        await vm.SaveCommand.ExecuteAsync(null);
        vm.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(before + 7);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci => ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup);
        vm.Notifications.ToastTime = TimeSpan.FromMilliseconds(20);

        await vm.RestoreBackupCommand.ExecuteAsync(null);

        vm.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(before);
        Saved().Campaign.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(before);
        vm.IsDirty.Should().BeFalse();
        vm.IsBusy.Should().BeFalse();
        await Task.Delay(150);
        vm.Notifications.Toast.Should().StartWith("Restored the backup from").And.Contain("played").And.Contain("kept as a backup", "the message stays until dismissed");
        await Dialogs.Received().PickBackupAsync(
            Arg.Is<BackupChoice>(o => o.Backup == null && o.Title == "Open save now"),
            Arg.Is<IReadOnlyList<BackupChoice>>(l => l.Count == 1 && l[0].Backup != null && l[0].Title.StartsWith("Backed up")));
        Directory.GetFiles(Path.Combine(ScratchDir, "backups")).Should().HaveCount(2, "the edited file was kept before the restore");
    }

    [Fact]
    public async Task SavedAndRestoredToasts_OpenTheBackupsFolder_EvenOnceTheSaveIsClosed()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        string backups = Path.Combine(ScratchDir, "backups");
        vm.Notifications.Notify("anything else", FAInfoBarSeverity.Success);
        vm.Notifications.HasToastFolder.Should().BeFalse("only a toast about a backup has the button");
        await vm.OpenBackupsCommand.ExecuteAsync(null);
        await Dialogs.DidNotReceive().OpenFolderAsync(Arg.Any<string>());

        AddGold(vm);
        await vm.SaveCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Be("Saved. Previous version backed up.");
        vm.Notifications.HasToastFolder.Should().BeTrue();
        Directory.GetFiles(backups).Should().ContainSingle();
        await vm.CloseCommand.ExecuteAsync(null);
        await vm.OpenBackupsCommand.ExecuteAsync(null);
        await Dialogs.Received(1).OpenFolderAsync(backups);

        await vm.OpenAsync(SavePath);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci => ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup);
        await vm.RestoreBackupCommand.ExecuteAsync(null);
        await vm.OpenBackupsCommand.ExecuteAsync(null);
        await Dialogs.Received(2).OpenFolderAsync(backups);
    }

    [Fact]
    public async Task RestoreBackup_WithoutABackup_SaysSo_AndWithACancelledPick_ChangesNothing()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        await vm.RestoreBackupCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Contain("No backup");
        await Dialogs.DidNotReceive().PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>());

        AddGold(vm);
        await vm.SaveCommand.ExecuteAsync(null);
        AddGold(vm);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns((SaveBackup?)null);
        await vm.RestoreBackupCommand.ExecuteAsync(null);

        vm.IsDirty.Should().BeTrue("a cancelled pick keeps the unsaved edit and asks nothing");
        await Dialogs.DidNotReceive().ConfirmDiscardAsync();
    }

    [Fact]
    public void Launcher_SaysWhyItIsEmpty_AndOffersAWayOut()
    {
        Use(Fixtures.ThreePlayers);
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns((string?)null);
        MainViewModel vm = Create(locator: locator);
        vm.LauncherNotice!.Title.Should().Be("Wartales not found");
        vm.LauncherNotice.Command.Should().BeSameAs(vm.ChooseGameFolderCommand, "no save can be read without the game, so Browse would fail");
        vm.BrowseCommand.CanExecute(null).Should().BeFalse();
        vm.OpenSavesFolderCommand.CanExecute(null).Should().BeFalse();
        vm.GameMissingTip.Should().NotBeNull();

        locator.FindGameDir().Returns("game");
        locator.ListSaves("game").Returns([]);
        vm.RefreshCommand.Execute(null);
        vm.LauncherNotice!.Title.Should().Be("No saves found");
        vm.LauncherNotice.Command.Should().BeSameAs(vm.BrowseCommand);
        vm.BrowseCommand.CanExecute(null).Should().BeTrue();
        vm.GameMissingTip.Should().BeNull();

        locator.ListSaves("game").Returns([SavePath]);
        vm.RefreshCommand.Execute(null);
        vm.LauncherNotice.Should().BeNull();
    }

    [Fact]
    public async Task Launcher_ListsTheSavesOfTheInstall_AndOpensTheSelectedOrBrowsedOne()
    {
        Use(Fixtures.ThreePlayers);
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns("game");
        locator.ListSaves("game").Returns([SavePath, Path.Combine(ScratchDir, "not-a-save.dat")]);

        MainViewModel vm = Create(locator: locator);

        vm.Saves.Should().ContainSingle().Which.Path.Should().Be(SavePath); // the unreadable file is left out
        await vm.OpenAsync();
        Dialogs.BrowseSaveAsync().Returns((string?)null);
        await vm.BrowseCommand.ExecuteAsync(null);
        vm.IsLoaded.Should().BeFalse("nothing is selected, and the picker was cancelled");

        vm.SelectedSave = vm.Saves[0];
        await vm.OpenAsync();
        vm.IsLoaded.Should().BeTrue();

        await vm.CloseCommand.ExecuteAsync(null);
        Dialogs.BrowseSaveAsync().Returns(SavePath);
        await vm.BrowseCommand.ExecuteAsync(null);
        vm.IsLoaded.Should().BeTrue();
    }

    [Fact]
    public async Task ChooseGameFolder_ListsTheSavesOfTheChosenInstall_OrSaysWhatWentWrong()
    {
        Use(Fixtures.ThreePlayers);
        string game = Directory.CreateDirectory(Path.Combine(ScratchDir, "game")).FullName;
        File.WriteAllText(Path.Combine(game, "Wartales.exe"), string.Empty);
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns(_ => Settings.Current.GameFolder);
        locator.ListSaves(game).Returns([SavePath]);
        MainViewModel vm = Create(locator: locator);

        Dialogs.PickFolderAsync(Arg.Any<string>()).Returns((string?)null);
        await vm.ChooseGameFolderCommand.ExecuteAsync(null);
        Dialogs.PickFolderAsync(Arg.Any<string>()).Returns(game);
        await vm.ChooseGameFolderCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Contain("not a Wartales folder", "there is no res.pak");
        vm.HasGame.Should().BeFalse();
        Settings.DidNotReceive().Save(Arg.Any<UserSettings>());

        File.WriteAllText(Path.Combine(game, "res.pak"), string.Empty);
        await vm.ChooseGameFolderCommand.ExecuteAsync(null);
        Settings.Current.GameFolder.Should().Be(game);
        vm.HasGame.Should().BeTrue();
        vm.LauncherNotice.Should().BeNull();
        vm.Saves.Should().ContainSingle().Which.Path.Should().Be(SavePath);
        vm.BrowseCommand.CanExecute(null).Should().BeTrue();

        Settings.When(s => s.Save(Arg.Any<UserSettings>())).Do(_ => throw new UnauthorizedAccessException("denied"));
        await vm.ChooseGameFolderCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Contain("Could not keep the folder");
    }

    [Fact]
    public async Task OpenSavesFolder_ShowsTheSaveFolderOfTheInstall_WhenThereIsOne()
    {
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns((string?)null);
        locator.ListSaves(Arg.Any<string>()).Returns([]);
        MainViewModel vm = Create(locator: locator);
        await vm.OpenSavesFolderCommand.ExecuteAsync(null);
        await Dialogs.DidNotReceive().OpenFolderAsync(Arg.Any<string>());

        locator.FindGameDir().Returns(@"C:\Games\Wartales");
        await vm.OpenSavesFolderCommand.ExecuteAsync(null);
        await Dialogs.Received(1).OpenFolderAsync(Path.Combine(@"C:\Games\Wartales", "save"));
    }

    [Fact]
    public async Task Restore_IsRefused_WhenWartalesStartedMeanwhile_AndTheSaveStaysAsItWas()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        AddGold(vm);
        await vm.SaveCommand.ExecuteAsync(null);
        byte[] saved = File.ReadAllBytes(SavePath);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci => ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup);
        Guard.IsGameRunning.Returns(true); // started after the editor last looked

        await vm.RestoreBackupCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Be("Close Wartales before restoring.");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Warning);
        File.ReadAllBytes(SavePath).Should().Equal(saved);
        vm.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Restore_OfABackupThatIsGone_SaysItFailed_AndKeepsTheSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        AddGold(vm);
        await vm.SaveCommand.ExecuteAsync(null);
        byte[] saved = File.ReadAllBytes(SavePath);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci =>
        {
            SaveBackup pick = ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup!;
            File.Delete(pick.Path); // removed by hand while the dialog was open
            return pick;
        });

        await vm.RestoreBackupCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().StartWith("Restore failed");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
        File.ReadAllBytes(SavePath).Should().Equal(saved);
        vm.IsLoaded.Should().BeTrue("the open save is still the one on disk");
    }
}
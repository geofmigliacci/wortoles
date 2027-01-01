using FluentAvalonia.UI.Controls;

using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Saves;
using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Domain;
using Wortoles.Domain.Players;
using Wortoles.Format.Haxe;
using Wortoles.Infrastructure.Install;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;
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
        MainViewModel vm = Create(saves: Fixtures.Service(TestGame.Loader(TestDoubles.NoGame())));

        await vm.Launcher.OpenAsync(SavePath);

        vm.Editor.IsLoaded.Should().BeFalse();
        vm.Notifications.Toast.Should().Contain("Wartales was not found");
    }

    [Fact]
    public async Task Open_ReportsTheDirtyStateOnce_ButEditsAfterwardsStillCount()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create();
        int notified = 0;
        vm.Editor.PropertyChanged += (_, e) => notified += e.PropertyName == nameof(EditorViewModel.IsDirty) ? 1 : 0;

        await vm.Launcher.OpenAsync(SavePath);
        notified.Should().Be(1, "filling the pages is not an edit, and each notice re-walks every row");

        AddGold(vm);
        notified.Should().BeGreaterThan(1);
        vm.Editor.IsDirty.Should().BeTrue();
    }

    [Fact]
    public async Task WindowTitle_NamesTheSave_AndStarsUnsavedEdits()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create();
        vm.WindowTitle.Should().Be("Wortoles");

        await vm.Launcher.OpenAsync(SavePath);
        string name = vm.Editor.CurrentSummary!.GameName;
        vm.WindowTitle.Should().Be($"{name} – Wortoles");

        AddGold(vm);
        vm.WindowTitle.Should().Be($"{name}* – Wortoles");
    }

    [Fact]
    public async Task Open_ClearsTheBusyFlag_AndToastsTheFailure_WhenTheSaveCannotBeRead()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        vm.Editor.IsBusy.Should().BeFalse();
        vm.Editor.IsLoaded.Should().BeTrue();
        vm.Notifications.HasToast.Should().BeFalse();

        await vm.Launcher.OpenAsync(Path.Combine(ScratchDir, "missing.dat"));

        vm.Editor.IsBusy.Should().BeFalse();
        vm.Editor.IsLoaded.Should().BeFalse();
        vm.Notifications.Status.Should().StartWith("Open failed");
        vm.Notifications.Toast.Should().StartWith("Open failed");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
    }

    [Fact]
    public async Task Open_SelectsTheFirstFighter()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);

        vm.Party.SelectedUnit.Should().NotBeNull().And.BeSameAs(vm.Party.VisibleUnits.First());
        vm.Editor.IsDirty.Should().BeFalse("selecting a fighter is not an edit");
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

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Editor.IsDirty.Should().BeFalse("the save was re-read");
        vm.PageIndex.Should().Be(2);
        vm.Party.SelectedUnit.Should().NotBeNull().And.NotBeSameAs(unit);
        vm.Party.SelectedUnit!.Unit.Uid.Should().Be(unit.Unit.Uid);
        vm.Chest.SelectedPlayer!.PlayerUid.Should().Be(other.PlayerUid);

        await vm.Launcher.OpenAsync(SavePath);
        vm.PageIndex.Should().Be(0, "opening a save starts on the first tab");
    }

    [Fact]
    public async Task Open_ShowsTheEditorOnlyOnceTheUnitsAreResolved_AndSelectsTheSaveRow()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create(TestDoubles.FakeGame());
        vm.Editor.IsLoaded.Should().BeFalse();
        bool shownEarly = false;
        vm.Party.Units.CollectionChanged += (_, _) => shownEarly |= vm.Editor.IsLoaded;
        SaveRow row = new(new SaveSummaryReader(new HaxeSerializer()).Read(SavePath)!);
        vm.Launcher.Saves.Add(row);

        Task opening = vm.Launcher.OpenAsync(SavePath);
        vm.Editor.IsBusy.Should().BeTrue("the launcher shows the row loader while the save is read");
        await opening;

        shownEarly.Should().BeFalse();
        vm.Launcher.SelectedSave.Should().Be(row);
        row.IsOpening.Should().BeFalse("only while the save is read");
        (vm.Editor.IsBusy, vm.Editor.IsLoaded, vm.Editor.IsDirty).Should().Be((false, true, false));
        vm.Party.Units.Should().OnlyContain(u => u.MaxLevel == 15, "the editor is shown after the units were resolved");
    }

    [Fact]
    public async Task Save_WhileTheGameRuns_WarnsAndWritesNothing()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel vm = Create(gameRunning: true);
        await vm.Launcher.OpenAsync(SavePath);
        AddGold(vm);
        byte[] before = await File.ReadAllBytesAsync(SavePath);

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Contain("Close Wartales");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Warning);
        (await File.ReadAllBytesAsync(SavePath)).Should().Equal(before);
        vm.Editor.IsDirty.Should().BeTrue();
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
        await vm.Launcher.OpenAsync(SavePath);
        AddGold(vm);

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Be("Save failed: disk full");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
        vm.Editor.IsDirty.Should().BeTrue();
        vm.Editor.IsLoaded.Should().BeTrue();
    }

    [Fact]
    public async Task Save_WhenTheWrittenSaveCannotBeReadAgain_SaysSo_AndGoesBackToTheLauncher()
    {
        Use(Fixtures.ThreePlayers);
        SaveService real = Fixtures.Service();
        ISaveService saves = Substitute.For<ISaveService>();
        saves.OpenAsync(Arg.Any<string>()).Returns(call => real.OpenAsync(call.Arg<string>()), _ => throw new IOException("drive gone"));
        MainViewModel vm = Create(saves: saves);
        await vm.Launcher.OpenAsync(SavePath);
        AddGold(vm);

        await vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Be("Open failed: drive gone");
        (vm.Editor.IsLoaded, vm.Editor.IsBusy).Should().Be((false, false));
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
        await vm.Launcher.OpenAsync(SavePath);
        AddGold(vm);

        Task saving = vm.Editor.SaveCommand.ExecuteAsync(null);

        vm.Editor.IsBusy.Should().BeTrue();
        vm.Editor.SaveCommand.CanExecute(null).Should().BeFalse();
        vm.Editor.CloseCommand.CanExecute(null).Should().BeFalse();
        (await vm.Editor.CanLeaveAsync()).Should().BeFalse("the window must not close in the middle of a write");

        release.Set();
        await saving;

        (vm.Editor.IsBusy, vm.Editor.IsDirty).Should().Be((false, false));
        vm.Editor.SaveCommand.CanExecute(null).Should().BeTrue();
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

        await vm.Launcher.OpenAsync(other.Path);

        (vm.Editor.CurrentPath, vm.Editor.IsDirty, vm.Editor.IsBusy).Should().Be((other.Path, false, false));
        Saved().Campaign.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(count);
    }

    [Fact]
    public async Task Close_AsksOnlyWhenDirty_AndDoesWhatIsAnswered()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        await vm.Editor.CloseCommand.ExecuteAsync(null);
        await Dialogs.DidNotReceive().ConfirmDiscardAsync();
        vm.Editor.IsLoaded.Should().BeFalse();

        await vm.Launcher.OpenAsync(SavePath);
        AddGold(vm);
        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Cancel);
        await vm.Editor.CloseCommand.ExecuteAsync(null);
        (vm.Editor.IsLoaded, vm.Editor.IsDirty).Should().Be((true, true));

        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Discard);
        await vm.Editor.CloseCommand.ExecuteAsync(null);
        vm.Editor.IsLoaded.Should().BeFalse();
        vm.Party.Units.Should().BeEmpty();
        vm.Wallet.Resources.Should().BeEmpty();
        vm.Editor.CurrentPath.Should().BeNull();

        await vm.Launcher.OpenAsync(SavePath);
        ResourceRow gold = vm.Wallet.Resources.First(r => r.Kind == "Gold");
        int count = gold.Count + 7;
        gold.Count = count;
        Dialogs.ConfirmDiscardAsync().Returns(DiscardChoice.Save);
        await vm.Editor.CloseCommand.ExecuteAsync(null);
        vm.Editor.IsLoaded.Should().BeFalse();
        Saved().Campaign.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(count);
    }

    [Fact]
    public async Task GameRunning_WarnsInTheEditor_AndOnlySaveAndRestoreAreBlocked()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel running = Create(gameRunning: true);
        running.Editor.IsGameRunning.Should().BeTrue();
        running.Editor.ShowGameWarning.Should().BeFalse("the warning is for the editor, not the launcher");

        await running.Launcher.OpenAsync(SavePath);

        running.Editor.ShowGameWarning.Should().BeTrue();
        running.Editor.SaveCommand.CanExecute(null).Should().BeFalse();
        running.Editor.RestoreBackupCommand.CanExecute(null).Should().BeFalse();
        running.Editor.CloseCommand.CanExecute(null).Should().BeTrue();

        MainViewModel idle = Create();
        await idle.Launcher.OpenAsync(SavePath);
        idle.Editor.ShowGameWarning.Should().BeFalse();
        idle.Editor.SaveCommand.CanExecute(null).Should().BeTrue();
        idle.Editor.RestoreBackupCommand.CanExecute(null).Should().BeTrue();
    }

    [Fact]
    public async Task FrenchTexts_WarnInTheEditor_OnlyWhenTheEnglishOnesAreMissing()
    {
        Use(Fixtures.ThreePlayers);
        MainViewModel french = Create(new GameCatalog { Language = "fr" });
        french.Editor.ShowFrenchWarning.Should().BeFalse("the warning is for the editor, not the launcher");

        await french.Launcher.OpenAsync(SavePath);

        french.Editor.ShowFrenchWarning.Should().BeTrue();

        MainViewModel english = Create();
        await english.Launcher.OpenAsync(SavePath);
        english.Editor.ShowFrenchWarning.Should().BeFalse();
    }

    [Fact]
    public void About_NamesTheInstalledGame_AndOnlyTheAppOtherwise()
    {
        Use(Fixtures.ThreePlayers);
        Create().Launcher.About.Should().Be($"Wortoles {AppInfo.Version}");

        Installed.Find().Returns(new InstalledGame("1.0.49997", GameStore.Steam, "27409922"));
        Create().Launcher.About.Should().Be($"Wartales 1.0.49997 · build 27409922 (Steam) · Wortoles {AppInfo.Version}");
    }

    [Fact]
    public async Task CopyDiagnostics_PutsOnlyVersionsOnTheClipboard()
    {
        Use(Fixtures.ThreePlayers);
        Installed.Find().Returns(new InstalledGame("1.0.49997", GameStore.Steam, "27409922"));
        MainViewModel vm = Create();
        await vm.Launcher.OpenAsync(SavePath);
        string? copied = null;
        _ = Dialogs.CopyTextAsync(Arg.Do<string>(t => copied = t));

        await vm.Launcher.CopyDiagnosticsCommand.ExecuteAsync(null);

        copied.Should().StartWith($"Wortoles {AppInfo.Version}").And.Contain("Wartales 1.0.49997").And.Contain("Store: Steam");
        copied.Should().NotContain(vm.Editor.CurrentSummary!.GameName).And.NotContain(ScratchDir);
    }

    [Fact]
    public async Task RestoreBackup_PutsTheOlderSaveBack_AndReloadsIt()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        int before = vm.Wallet.Resources.First(r => r.Kind == "Gold").Count;
        vm.Wallet.Resources.First(r => r.Kind == "Gold").Count = before + 7;
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(before + 7);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci => ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup);
        vm.Notifications.ToastTime = TimeSpan.FromMilliseconds(20);

        await vm.Editor.RestoreBackupCommand.ExecuteAsync(null);

        vm.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(before);
        Saved().Campaign.Wallet.Resources.First(r => r.Kind == "Gold").Count.Should().Be(before);
        vm.Editor.IsDirty.Should().BeFalse();
        vm.Editor.IsBusy.Should().BeFalse();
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
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Be("Saved. Previous version backed up.");
        vm.Notifications.HasToastFolder.Should().BeTrue();
        Directory.GetFiles(backups).Should().ContainSingle();
        await vm.Editor.CloseCommand.ExecuteAsync(null);
        await vm.OpenBackupsCommand.ExecuteAsync(null);
        await Dialogs.Received(1).OpenFolderAsync(backups);

        await vm.Launcher.OpenAsync(SavePath);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci => ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup);
        await vm.Editor.RestoreBackupCommand.ExecuteAsync(null);
        await vm.OpenBackupsCommand.ExecuteAsync(null);
        await Dialogs.Received(2).OpenFolderAsync(backups);
    }

    [Fact]
    public async Task RestoreBackup_WithoutABackup_SaysSo_AndWithACancelledPick_ChangesNothing()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        await vm.Editor.RestoreBackupCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Contain("No backup");
        await Dialogs.DidNotReceive().PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>());

        AddGold(vm);
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        AddGold(vm);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns((SaveBackup?)null);
        await vm.Editor.RestoreBackupCommand.ExecuteAsync(null);

        vm.Editor.IsDirty.Should().BeTrue("a cancelled pick keeps the unsaved edit and asks nothing");
        await Dialogs.DidNotReceive().ConfirmDiscardAsync();
    }

    [Fact]
    public void Launcher_SaysWhyItIsEmpty_AndOffersAWayOut()
    {
        Use(Fixtures.ThreePlayers);
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns((string?)null);
        MainViewModel vm = Create(locator: locator);
        vm.Launcher.LauncherNotice!.Title.Should().Be("Wartales not found");
        vm.Launcher.LauncherNotice.Command.Should().BeSameAs(vm.Launcher.ChooseGameFolderCommand, "no save can be read without the game, so Browse would fail");
        vm.Launcher.BrowseCommand.CanExecute(null).Should().BeFalse();
        vm.Launcher.OpenSavesFolderCommand.CanExecute(null).Should().BeFalse();
        vm.Launcher.GameMissingTip.Should().NotBeNull();

        locator.FindGameDir().Returns("game");
        locator.ListSaves("game").Returns([]);
        vm.Launcher.RefreshCommand.Execute(null);
        vm.Launcher.LauncherNotice!.Title.Should().Be("No saves found");
        vm.Launcher.LauncherNotice.Command.Should().BeSameAs(vm.Launcher.BrowseCommand);
        vm.Launcher.BrowseCommand.CanExecute(null).Should().BeTrue();
        vm.Launcher.GameMissingTip.Should().BeNull();

        locator.ListSaves("game").Returns([SavePath]);
        vm.Launcher.RefreshCommand.Execute(null);
        vm.Launcher.LauncherNotice.Should().BeNull();
    }

    [Fact]
    public async Task Launcher_ListsTheSavesOfTheInstall_AndOpensTheSelectedOrBrowsedOne()
    {
        Use(Fixtures.ThreePlayers);
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns("game");
        locator.ListSaves("game").Returns([SavePath, Path.Combine(ScratchDir, "not-a-save.dat")]);

        MainViewModel vm = Create(locator: locator);

        vm.Launcher.Saves.Should().ContainSingle().Which.Path.Should().Be(SavePath); // the unreadable file is left out
        await vm.Launcher.OpenAsync();
        Dialogs.BrowseSaveAsync().Returns((string?)null);
        await vm.Launcher.BrowseCommand.ExecuteAsync(null);
        vm.Editor.IsLoaded.Should().BeFalse("nothing is selected, and the picker was cancelled");

        vm.Launcher.SelectedSave = vm.Launcher.Saves[0];
        await vm.Launcher.OpenAsync();
        vm.Editor.IsLoaded.Should().BeTrue();

        await vm.Editor.CloseCommand.ExecuteAsync(null);
        Dialogs.BrowseSaveAsync().Returns(SavePath);
        await vm.Launcher.BrowseCommand.ExecuteAsync(null);
        vm.Editor.IsLoaded.Should().BeTrue();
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
        await vm.Launcher.ChooseGameFolderCommand.ExecuteAsync(null);
        Dialogs.PickFolderAsync(Arg.Any<string>()).Returns(game);
        await vm.Launcher.ChooseGameFolderCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Contain("not a Wartales folder", "there is no res.pak");
        vm.Launcher.HasGame.Should().BeFalse();
        Settings.DidNotReceive().Save(Arg.Any<UserSettings>());

        File.WriteAllText(Path.Combine(game, "res.pak"), string.Empty);
        await vm.Launcher.ChooseGameFolderCommand.ExecuteAsync(null);
        Settings.Current.GameFolder.Should().Be(game);
        vm.Launcher.HasGame.Should().BeTrue();
        vm.Launcher.LauncherNotice.Should().BeNull();
        vm.Launcher.Saves.Should().ContainSingle().Which.Path.Should().Be(SavePath);
        vm.Launcher.BrowseCommand.CanExecute(null).Should().BeTrue();

        Settings.When(s => s.Save(Arg.Any<UserSettings>())).Do(_ => throw new UnauthorizedAccessException("denied"));
        await vm.Launcher.ChooseGameFolderCommand.ExecuteAsync(null);
        vm.Notifications.Toast.Should().Contain("Could not keep the folder");
    }

    [Fact]
    public async Task OpenSavesFolder_ShowsTheSaveFolderOfTheInstall_WhenThereIsOne()
    {
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns((string?)null);
        locator.ListSaves(Arg.Any<string>()).Returns([]);
        MainViewModel vm = Create(locator: locator);
        await vm.Launcher.OpenSavesFolderCommand.ExecuteAsync(null);
        await Dialogs.DidNotReceive().OpenFolderAsync(Arg.Any<string>());

        locator.FindGameDir().Returns(@"C:\Games\Wartales");
        await vm.Launcher.OpenSavesFolderCommand.ExecuteAsync(null);
        await Dialogs.Received(1).OpenFolderAsync(Path.Combine(@"C:\Games\Wartales", "save"));
    }

    [Fact]
    public async Task Restore_IsRefused_WhenWartalesStartedMeanwhile_AndTheSaveStaysAsItWas()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        AddGold(vm);
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        byte[] saved = File.ReadAllBytes(SavePath);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci => ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup);
        Guard.IsGameRunning.Returns(true); // started after the editor last looked

        await vm.Editor.RestoreBackupCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().Be("Close Wartales before restoring.");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Warning);
        File.ReadAllBytes(SavePath).Should().Equal(saved);
        vm.Editor.IsBusy.Should().BeFalse();
    }

    [Fact]
    public async Task Restore_OfABackupThatIsGone_SaysItFailed_AndKeepsTheSave()
    {
        MainViewModel vm = await OpenAsync(Fixtures.ThreePlayers);
        AddGold(vm);
        await vm.Editor.SaveCommand.ExecuteAsync(null);
        byte[] saved = File.ReadAllBytes(SavePath);
        Dialogs.PickBackupAsync(Arg.Any<BackupChoice>(), Arg.Any<IReadOnlyList<BackupChoice>>()).Returns(ci =>
        {
            SaveBackup pick = ci.Arg<IReadOnlyList<BackupChoice>>()[0].Backup!;
            File.Delete(pick.Path); // removed by hand while the dialog was open
            return pick;
        });

        await vm.Editor.RestoreBackupCommand.ExecuteAsync(null);

        vm.Notifications.Toast.Should().StartWith("Restore failed");
        vm.Notifications.ToastSeverity.Should().Be(FAInfoBarSeverity.Error);
        File.ReadAllBytes(SavePath).Should().Equal(saved);
        vm.Editor.IsLoaded.Should().BeTrue("the open save is still the one on disk");
    }
}
using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.Logging;

using Wortoles.App.Common;
using Wortoles.App.Pages;
using Wortoles.App.Pages.Compendium;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Saves;
using Wortoles.App.Pages.Ways;
using Wortoles.App.Services;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Shell;

/// <summary>The window's shell: the launcher, which page is shown, and open / save / close. Everything editable lives in the <see cref="ISaveSection"/>s.</summary>
public partial class MainViewModel : ObservableObject
{
    private readonly ISaveSession session;
    private readonly IItemIconProvider icons;
    private readonly IDialogService dialogs;
    private readonly ILogger<MainViewModel> logger;
    private readonly ISaveSection[] sections;
    private SaveDocument? doc;
    private bool loading;
    private bool askingAboutError;
    [ObservableProperty] private SaveRow? selectedSave;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(WindowTitle))] private SaveSummary? currentSummary;
    [ObservableProperty] private string? currentPath;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CloseCommand), nameof(RestoreBackupCommand))] private bool isBusy;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CurrentPage))] private int pageIndex;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CloseCommand), nameof(RestoreBackupCommand)), NotifyPropertyChangedFor(nameof(IsLauncher), nameof(WindowTitle), nameof(ShowGameWarning), nameof(ShowFrenchWarning))] private bool isLoaded;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RestoreBackupCommand)), NotifyPropertyChangedFor(nameof(ShowGameWarning))] private bool isGameRunning;
    [ObservableProperty] private string about = string.Empty;

    /// <summary>False while the game is not found: no save can be read without its data, so Browse and the saves folder wait for it.</summary>
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(BrowseCommand), nameof(OpenSavesFolderCommand)), NotifyPropertyChangedFor(nameof(GameMissingTip))] private bool hasGame = true;

    /// <summary>Why the launcher lists no save; null when it lists some.</summary>
    [ObservableProperty] private EmptyNotice? launcherNotice;

    public MainViewModel(
        ISaveSession session,
        IItemIconProvider icons,
        IDialogService dialogs,
        ILogger<MainViewModel> logger,
        NotificationViewModel notifications,
        PartyViewModel party,
        WalletViewModel wallet,
        ChestViewModel chest,
        WaysViewModel ways,
        CompendiumViewModel compendium)
    {
        this.session = session;
        this.icons = icons;
        this.dialogs = dialogs;
        this.logger = logger;
        Notifications = notifications;
        Party = party;
        Wallet = wallet;
        Chest = chest;
        Ways = ways;
        Compendium = compendium;
        Inventory = new InventoryViewModel(wallet, chest);
        Pages = [party, Inventory, ways, compendium];
        sections = [party, wallet, ways, compendium, chest];
        foreach (ISaveSection section in sections)
        {
            section.EditsChanged += () =>
            {
                if (loading)
                {
                    return; // a page being built is not an edit; LoadSections reports the final state once
                }

                UpdateDirty();
            };
        }

        // Ways and Compendium show the same learned knowledge.
        ways.EditsChanged += compendium.Refresh;
        compendium.EditsChanged += ways.Refresh;
        Chest.Failed += message => Notifications.Notify(message, FAInfoBarSeverity.Warning);
        Party.Failed += message => Notifications.Notify(message, FAInfoBarSeverity.Warning);
        Refresh();
    }

    public NotificationViewModel Notifications { get; }
    public PartyViewModel Party { get; }
    public WalletViewModel Wallet { get; }
    public ChestViewModel Chest { get; }
    public WaysViewModel Ways { get; }
    public CompendiumViewModel Compendium { get; }

    public InventoryViewModel Inventory { get; }

    public ObservableCollection<SaveRow> Saves { get; } = [];

    /// <summary>The editor's pages, in tab order. <see cref="PageIndex"/> picks the shown one.</summary>
    public IReadOnlyList<IPage> Pages { get; }

    public IPage CurrentPage
    {
        get => Pages[PageIndex];
        set
        {
            if (value is not null)
            {
                PageIndex = Pages.ToList().IndexOf(value);
            }
        }
    }

    public bool IsLauncher => !IsLoaded;

    /// <summary>Why Browse and the saves folder are greyed; null while the game is found.</summary>
    public string? GameMissingTip => HasGame ? null : "Needs Wartales: choose its folder first";

    /// <summary>Warns, in the editor, that Wartales runs and nothing can be saved.</summary>
    public bool ShowGameWarning => IsLoaded && IsGameRunning;

    /// <summary>Warns, in the editor, that the game's texts are in French because its English ones could not be read.</summary>
    public bool ShowFrenchWarning => IsLoaded && doc?.Catalog.HasLanguage("en") == false;

    /// <summary>For the bindings, worked out once per edit: <see cref="SaveDocument.HasChanges"/> plans the whole write.</summary>
    public bool IsDirty { get; private set; }

    /// <summary>"Save name* - Wortoles" (star = unsaved edits); plain "Wortoles" on the launcher.</summary>
    public string WindowTitle => IsLoaded && CurrentSummary is not null
        ? $"{CurrentSummary.GameName}{(IsDirty ? "*" : "")} – Wortoles"
        : "Wortoles";

    private bool CanSaveOrClose => IsLoaded && !IsBusy;

    /// <summary>Wartales rewrites its save on exit, so nothing is written while it runs.</summary>
    private bool CanWrite => CanSaveOrClose && !IsGameRunning;

    /// <summary>Asks whether Wartales runs now; called on a timer, so the warning appears (and goes) without a click.</summary>
    public void CheckGame() => IsGameRunning = session.IsGameRunning;

    /// <summary>For what nothing else caught: logged, then the user chooses whether to carry on. True when they want to exit.</summary>
    public async Task<bool> ReportUnexpectedAsync(Exception e)
    {
        logger.LogError(e, "Unexpected error");
        if (askingAboutError)
        {
            return false;
        }

        askingAboutError = true;
        try
        {
            return await dialogs.ConfirmExitAsync($"{e.Message}\n\nExit closes without saving. If you continue, close and reopen the save before editing more.\n\nDetails are in {AppLog.Folder}.");
        }
        catch (Exception failed)
        {
            // Left to the global handler, this would ask again, fail again, and so on.
            logger.LogError(failed, "Could not show the error");
            Notifications.Notify($"Unexpected error: {e.Message}. Details are in {AppLog.Folder}.", FAInfoBarSeverity.Error);
            return false;
        }
        finally
        {
            askingAboutError = false;
        }
    }

    /// <summary>Opens a save (the selected one when no path is given), asking first if edits would be lost.</summary>
    [RelayCommand]
    public async Task OpenAsync(string? path = null)
    {
        path ??= SelectedSave?.Path;
        if (path is null || IsBusy || !await CanLeaveAsync())
        {
            return;
        }

        IsBusy = true;
        SaveRow? row = Saves.FirstOrDefault(s => s.Path == path);
        SelectedSave = row;
        row?.IsOpening = true;
        Notifications.Report($"Opening {Path.GetFileName(path)}...", FAInfoBarSeverity.Informational);
        try
        {
            // Opening loads the game's catalog and builds the campaign; then the icon sheets, so every tab is complete when the editor appears.
            LoadedSave read = await session.OpenAsync(path);
            if (read.Doc.Catalog.LanguageProblem is { } problem)
            {
                logger.LogWarning("The game's English texts: {Problem}", problem);
            }

            await icons.PreloadAsync(read.Doc.Catalog, read.Doc.Campaign.Units.Where(u => u.InParty).Select(FighterScene.Of));
            await Fill(read);
            Finish(path);
            logger.LogInformation("Opened {File} ({Game})", Path.GetFileName(path), session.Game is { } game ? AppInfo.GameLabel(game) : "game not found");
        }
        catch (Exception e)
        {
            logger.LogError(e, "Open failed");
            IsLoaded = false;
            Notifications.Notify("Open failed: " + e.Message, FAInfoBarSeverity.Error);
        }
        finally
        {
            row?.IsOpening = false;
            IsBusy = false;
        }
    }

    /// <summary>True when it is fine to drop the loaded save: clean, discarded, or saved on request.</summary>
    public async Task<bool> CanLeaveAsync()
    {
        if (IsBusy && IsLoaded)
        {
            return false; // the save is being written
        }

        // Asked of the document, not the cached flag: this is what keeps edits from being dropped.
        if (!IsLoaded || doc?.HasChanges != true)
        {
            return true;
        }

        return await dialogs.ConfirmDiscardAsync() switch
        {
            DiscardChoice.Save => await SaveCoreAsync(),
            DiscardChoice.Discard => true,
            _ => false,
        };
    }

    /// <summary>A toast is about what you just did, so it does not follow you to another page.</summary>
    partial void OnPageIndexChanged(int value) => Notifications.Toast = null;

    [RelayCommand]
    private void Refresh()
    {
        Saves.Clear();
        About = AppInfo.About(session.Game);
        CheckGame();
        IReadOnlyList<SaveSummary>? found = session.ListSaves();
        HasGame = found is not null;
        if (found is null)
        {
            LauncherNotice = new(FASymbol.Help, "Wartales not found",
                "The editor reads items, skills and pictures from the installed game, so it needs it to open a save. Steam, GOG, Epic and Xbox installs are found on their own; for any other, choose the game's folder.",
                "Choose the Wartales folder...", ChooseGameFolderCommand);
            Notifications.Report("Wartales install not found; choose its folder.", FAInfoBarSeverity.Warning);
            return;
        }

        foreach (SaveSummary summary in found)
        {
            Saves.Add(new SaveRow(summary));
        }

        LauncherNotice = Saves.Count > 0 ? null : new(FASymbol.OpenFolder, "No saves found", "There is no save to open in the Wartales folder. Browse to open one kept elsewhere.", "Browse...", BrowseCommand);
    }

    [RelayCommand]
    private async Task ChooseGameFolderAsync()
    {
        if (await dialogs.PickFolderAsync("Choose the Wartales folder") is not { } dir)
        {
            return;
        }

        try
        {
            if (!session.UseGameFolder(dir))
            {
                Notifications.Notify("This is not a Wartales folder: pick the one that holds Wartales.exe and res.pak.", FAInfoBarSeverity.Warning);
                return;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "Could not write the settings");
            Notifications.Notify("Could not keep the folder: " + e.Message, FAInfoBarSeverity.Error);
            return;
        }

        logger.LogInformation("Game folder chosen by the user");
        Refresh();
        Notifications.Notify("Wartales found.", FAInfoBarSeverity.Success);
    }

    [RelayCommand(CanExecute = nameof(HasGame))]
    private async Task BrowseAsync()
    {
        if (await dialogs.BrowseSaveAsync() is { } path)
        {
            await OpenAsync(path);
        }
    }

    [RelayCommand(CanExecute = nameof(HasGame))]
    private async Task OpenSavesFolderAsync()
    {
        if (session.SavesFolder is not { } folder)
        {
            Notifications.Notify("Wartales install not found; use Browse.", FAInfoBarSeverity.Warning);
            return;
        }

        await dialogs.OpenFolderAsync(folder);
    }

    /// <summary>The toast's button: opens the folder it speaks of, which stays right after the save is closed.</summary>
    [RelayCommand]
    private async Task OpenBackupsAsync()
    {
        if (Notifications.ToastFolder is { } folder)
        {
            await dialogs.OpenFolderAsync(folder);
        }
    }

    [RelayCommand(CanExecute = nameof(CanSaveOrClose))]
    private async Task CloseAsync()
    {
        if (!await CanLeaveAsync())
        {
            return;
        }

        doc = null;
        await LoadSections(null);
        CurrentPath = null;
        CurrentSummary = null;
        PageIndex = 0;
        IsLoaded = false;
        Refresh();
        logger.LogInformation("Closed the save");
        Notifications.Report("Open a save to start.", FAInfoBarSeverity.Informational);
    }

    /// <summary>Fills every section from the save; the task ends once they can be shown. The editor itself is shown by <see cref="Finish"/>.</summary>
    private Task Fill(LoadedSave save, object?[]? views = null)
    {
        doc = save.Doc;
        CurrentPath = save.Path;
        CurrentSummary = save.Summary;
        return LoadSections(doc, views);
    }

    private async Task LoadSections(SaveDocument? loaded, object?[]? views = null)
    {
        loading = true;
        try
        {
            await Task.WhenAll(sections.Select(s => s.LoadAsync(loaded?.Campaign, loaded?.Catalog)));
            for (int i = 0; i < sections.Length; i++)
            {
                sections[i].RestoreView(views?[i]);
            }
        }
        finally
        {
            loading = false;
        }

        UpdateDirty();
    }

    private void UpdateDirty()
    {
        IsDirty = doc?.HasChanges ?? false;
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(WindowTitle));
    }

    /// <summary>Swaps the launcher for the editor once a save is fully filled in.</summary>
    private void Finish(string path)
    {
        PageIndex = 0;
        IsLoaded = true;
        Notifications.Toast = null;
        Notifications.Report($"Loaded {Path.GetFileName(path)}: {Party.FighterCount} fighters.", FAInfoBarSeverity.Success);
    }

    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task SaveAsync() => await SaveCoreAsync();

    /// <summary>Puts one of the editor's backups back as the save; the file it replaces is backed up first.</summary>
    [RelayCommand(CanExecute = nameof(CanWrite))]
    private async Task RestoreBackupAsync()
    {
        if (CurrentPath is not { } path)
        {
            return;
        }

        IReadOnlyList<BackupEntry> backups = session.ListBackups(path);
        if (backups.Count == 0)
        {
            Notifications.Notify("No backup of this save yet: one is made each time you save.", FAInfoBarSeverity.Informational);
            return;
        }

        // The dialog first, then the unsaved edits: a cancelled pick must not cost the user a question.
        SaveSummary? open = CurrentSummary;
        if (await dialogs.PickBackupAsync(BackupChoice.Open(open), [.. backups.Select(b => BackupChoice.For(b, open))]) is not { } pick || !await CanLeaveAsync())
        {
            return;
        }

        IsBusy = true;
        try
        {
            if (!await session.RestoreAsync(path, pick))
            {
                Notifications.Notify("Close Wartales before restoring.", FAInfoBarSeverity.Warning);
                return;
            }

            logger.LogInformation("Restored a backup of {File}", Path.GetFileName(path));
            await ReloadAsync(path);
            string facts = CurrentSummary is { } now ? $" ({BackupChoice.Hours(now.PlayTime)} played, {now.UnitCount} units)" : "";
            Notifications.Notify($"Restored the backup from {pick.Time:dd-MM-yyyy HH:mm}{facts}. The save you replaced is kept as a backup.", FAInfoBarSeverity.Success, stays: true, folder: FileSaveBackup.FolderOf(path));
        }
        catch (Exception e)
        {
            logger.LogError(e, "Restore failed");
            Notifications.Notify("Restore failed: " + e.Message, FAInfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Puts what to say in a bug report on the clipboard: versions only, never a save's name, path or ids.</summary>
    [RelayCommand]
    private async Task CopyDiagnosticsAsync()
    {
        await dialogs.CopyTextAsync(AppInfo.Diagnostics(session.Game));
        Notifications.Notify("Copied the versions to the clipboard.", FAInfoBarSeverity.Success);
    }

    private async Task<bool> SaveCoreAsync()
    {
        if (doc is null || CurrentPath is null || IsBusy)
        {
            return false;
        }

        IsBusy = true;
        try
        {
            if (!await session.SaveAsync(CurrentPath, doc))
            {
                Notifications.Notify("Close Wartales before saving.", FAInfoBarSeverity.Warning);
                return false;
            }

            logger.LogInformation("Saved {File}", Path.GetFileName(CurrentPath));
            Notifications.Notify("Saved. Previous version backed up.", FAInfoBarSeverity.Success, folder: FileSaveBackup.FolderOf(CurrentPath));
            await ReloadAsync(CurrentPath);
            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Save failed");
            Notifications.Notify("Save failed: " + e.Message, FAInfoBarSeverity.Error);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Re-reads the save just written, so the editor shows what is on disk, and puts the user back where they were (same tab, player and selection).</summary>
    private async Task ReloadAsync(string path)
    {
        try
        {
            object?[] views = [.. sections.Select(s => s.CaptureView())];
            await Fill(await session.OpenAsync(path), views);
        }
        catch (Exception e)
        {
            logger.LogError(e, "Reload failed");
            IsLoaded = false;
            Notifications.Notify("Open failed: " + e.Message, FAInfoBarSeverity.Error);
        }
    }
}
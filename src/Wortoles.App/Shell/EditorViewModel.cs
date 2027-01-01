using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.Logging;

using Wortoles.App.Pages;
using Wortoles.App.Pages.Compendium;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Ways;
using Wortoles.App.Services;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Shell;

/// <summary>The open save: opens, saves, restores and closes it, and knows whether it has unsaved edits. What can be edited lives in the <see cref="ISaveSection"/>s.</summary>
public partial class EditorViewModel : ObservableObject
{
    private readonly ISaveSession session;
    private readonly IItemIconProvider icons;
    private readonly IDialogService dialogs;
    private readonly ILogger<EditorViewModel> logger;
    private readonly NotificationViewModel notifications;
    private readonly PartyViewModel party;
    private readonly ISaveSection[] sections;
    private SaveDocument? doc;
    private bool loading;
    [ObservableProperty] private SaveSummary? currentSummary;
    [ObservableProperty] private string? currentPath;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CloseCommand), nameof(RestoreBackupCommand))] private bool isBusy;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(CloseCommand), nameof(RestoreBackupCommand)), NotifyPropertyChangedFor(nameof(ShowGameWarning), nameof(ShowFrenchWarning))] private bool isLoaded;
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(RestoreBackupCommand)), NotifyPropertyChangedFor(nameof(ShowGameWarning))] private bool isGameRunning;

    public EditorViewModel(
        ISaveSession session,
        IItemIconProvider icons,
        IDialogService dialogs,
        ILogger<EditorViewModel> logger,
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
        this.notifications = notifications;
        this.party = party;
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
    }

    /// <summary>Raised once a save is filled in, just before the editor is shown; not when it is only read again.</summary>
    public event Action? Opened;

    /// <summary>Raised once the save is closed.</summary>
    public event Action? Closed;

    /// <summary>Warns, in the editor, that Wartales runs and nothing can be saved.</summary>
    public bool ShowGameWarning => IsLoaded && IsGameRunning;

    /// <summary>Warns, in the editor, that the game's texts are in French because its English ones could not be read.</summary>
    public bool ShowFrenchWarning => IsLoaded && doc?.Catalog.HasLanguage("en") == false;

    /// <summary>For the bindings, worked out once per edit: <see cref="SaveDocument.HasChanges"/> plans the whole write.</summary>
    public bool IsDirty { get; private set; }

    private bool CanSaveOrClose => IsLoaded && !IsBusy;

    /// <summary>Wartales rewrites its save on exit, so nothing is written while it runs.</summary>
    private bool CanWrite => CanSaveOrClose && !IsGameRunning;

    /// <summary>Asks whether Wartales runs now; called on a timer, so the warning appears (and goes) without a click.</summary>
    public void CheckGame() => IsGameRunning = session.IsGameRunning;

    /// <summary>Opens a save, asking first if edits would be lost.</summary>
    public async Task OpenAsync(string path)
    {
        if (IsBusy || !await CanLeaveAsync())
        {
            return;
        }

        IsBusy = true;
        notifications.Report($"Opening {Path.GetFileName(path)}...", FAInfoBarSeverity.Informational);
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
            notifications.Notify("Open failed: " + e.Message, FAInfoBarSeverity.Error);
        }
        finally
        {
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
        IsLoaded = false;
        Closed?.Invoke();
        logger.LogInformation("Closed the save");
        notifications.Report("Open a save to start.", FAInfoBarSeverity.Informational);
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
    }

    /// <summary>Swaps the launcher for the editor once a save is fully filled in.</summary>
    private void Finish(string path)
    {
        Opened?.Invoke();
        IsLoaded = true;
        notifications.Toast = null;
        notifications.Report($"Loaded {Path.GetFileName(path)}: {party.FighterCount} fighters.", FAInfoBarSeverity.Success);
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
            notifications.Notify("No backup of this save yet: one is made each time you save.", FAInfoBarSeverity.Informational);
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
                notifications.Notify("Close Wartales before restoring.", FAInfoBarSeverity.Warning);
                return;
            }

            logger.LogInformation("Restored a backup of {File}", Path.GetFileName(path));
            await ReloadAsync(path);
            string facts = CurrentSummary is { } now ? $" ({BackupChoice.Hours(now.PlayTime)} played, {now.UnitCount} units)" : "";
            notifications.Notify($"Restored the backup from {pick.Time:dd-MM-yyyy HH:mm}{facts}. The save you replaced is kept as a backup.", FAInfoBarSeverity.Success, stays: true, folder: FileSaveBackup.FolderOf(path));
        }
        catch (Exception e)
        {
            logger.LogError(e, "Restore failed");
            notifications.Notify("Restore failed: " + e.Message, FAInfoBarSeverity.Error);
        }
        finally
        {
            IsBusy = false;
        }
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
                notifications.Notify("Close Wartales before saving.", FAInfoBarSeverity.Warning);
                return false;
            }

            logger.LogInformation("Saved {File}", Path.GetFileName(CurrentPath));
            notifications.Notify("Saved. Previous version backed up.", FAInfoBarSeverity.Success, folder: FileSaveBackup.FolderOf(CurrentPath));
            await ReloadAsync(CurrentPath);
            return true;
        }
        catch (Exception e)
        {
            logger.LogError(e, "Save failed");
            notifications.Notify("Save failed: " + e.Message, FAInfoBarSeverity.Error);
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
            notifications.Notify("Open failed: " + e.Message, FAInfoBarSeverity.Error);
        }
    }
}
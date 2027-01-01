using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.Logging;

using Wortoles.App.Pages;
using Wortoles.App.Pages.Compendium;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Saves;
using Wortoles.App.Pages.Ways;
using Wortoles.App.Services;

namespace Wortoles.App.Shell;

/// <summary>The window's shell: its title, the page shown and the notifications. The <see cref="LauncherViewModel"/> lists the saves, the <see cref="EditorViewModel"/> holds the open one.</summary>
public partial class MainViewModel : ObservableObject
{
    private readonly IDialogService dialogs;
    private readonly ILogger<MainViewModel> logger;
    private bool askingAboutError;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(CurrentPage))] private int pageIndex;

    public MainViewModel(
        IDialogService dialogs,
        ILogger<MainViewModel> logger,
        NotificationViewModel notifications,
        LauncherViewModel launcher,
        EditorViewModel editor,
        PartyViewModel party,
        InventoryViewModel inventory,
        WaysViewModel ways,
        CompendiumViewModel compendium)
    {
        this.dialogs = dialogs;
        this.logger = logger;
        Notifications = notifications;
        Launcher = launcher;
        Editor = editor;
        Party = party;
        Inventory = inventory;
        Ways = ways;
        Compendium = compendium;
        Pages = [party, inventory, ways, compendium];
        editor.Opened += ShowFirstPage;
        editor.Closed += ShowFirstPage;
        editor.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(EditorViewModel.IsLoaded) or nameof(EditorViewModel.CurrentSummary) or nameof(EditorViewModel.IsDirty))
            {
                OnPropertyChanged(nameof(WindowTitle));
            }
        };
        Chest.Failed += message => Notifications.Notify(message, FAInfoBarSeverity.Warning);
        Party.Failed += message => Notifications.Notify(message, FAInfoBarSeverity.Warning);
    }

    public NotificationViewModel Notifications { get; }
    public LauncherViewModel Launcher { get; }
    public EditorViewModel Editor { get; }
    public PartyViewModel Party { get; }
    public InventoryViewModel Inventory { get; }
    public WalletViewModel Wallet => Inventory.Wallet;
    public ChestViewModel Chest => Inventory.Chest;
    public WaysViewModel Ways { get; }
    public CompendiumViewModel Compendium { get; }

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

    /// <summary>"Save name* - Wortoles" (star = unsaved edits); plain "Wortoles" on the launcher.</summary>
    public string WindowTitle => Editor is { IsLoaded: true, CurrentSummary: { } summary }
        ? $"{summary.GameName}{(Editor.IsDirty ? "*" : "")} – Wortoles"
        : "Wortoles";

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

    /// <summary>A toast is about what you just did, so it does not follow you to another page.</summary>
    partial void OnPageIndexChanged(int value) => Notifications.Toast = null;

    /// <summary>The toast's button: opens the folder it speaks of, which stays right after the save is closed.</summary>
    [RelayCommand]
    private async Task OpenBackupsAsync()
    {
        if (Notifications.ToastFolder is { } folder)
        {
            await dialogs.OpenFolderAsync(folder);
        }
    }

    private void ShowFirstPage() => PageIndex = 0;
}
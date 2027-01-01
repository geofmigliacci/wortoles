using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

using Microsoft.Extensions.Logging;

using Wortoles.App.Common;
using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Pages.Saves;

/// <summary>The first screen: the saves to open, and the game they are read with. The opening itself is the <see cref="EditorViewModel"/>'s.</summary>
public partial class LauncherViewModel : ObservableObject
{
    private readonly ISaveSession session;
    private readonly IDialogService dialogs;
    private readonly ILogger<LauncherViewModel> logger;
    private readonly NotificationViewModel notifications;
    [ObservableProperty] private SaveRow? selectedSave;
    [ObservableProperty] private string about = string.Empty;

    /// <summary>False while the game is not found: no save can be read without its data, so Browse and the saves folder wait for it.</summary>
    [ObservableProperty, NotifyCanExecuteChangedFor(nameof(BrowseCommand), nameof(OpenSavesFolderCommand)), NotifyPropertyChangedFor(nameof(GameMissingTip))] private bool hasGame = true;

    /// <summary>Why the launcher lists no save; null when it lists some.</summary>
    [ObservableProperty] private EmptyNotice? launcherNotice;

    public LauncherViewModel(ISaveSession session, IDialogService dialogs, ILogger<LauncherViewModel> logger, NotificationViewModel notifications, EditorViewModel editor)
    {
        this.session = session;
        this.dialogs = dialogs;
        this.logger = logger;
        this.notifications = notifications;
        Editor = editor;
        editor.Closed += Refresh;
        Refresh();
    }

    /// <summary>Opens the saves; the launcher waits while it is busy.</summary>
    public EditorViewModel Editor { get; }

    public ObservableCollection<SaveRow> Saves { get; } = [];

    /// <summary>Why Browse and the saves folder are greyed; null while the game is found.</summary>
    public string? GameMissingTip => HasGame ? null : "Needs Wartales: choose its folder first";

    /// <summary>Opens a save in the editor (the selected one when no path is given), marking its row meanwhile.</summary>
    [RelayCommand]
    public async Task OpenAsync(string? path = null)
    {
        path ??= SelectedSave?.Path;
        if (path is null || Editor.IsBusy)
        {
            return;
        }

        SaveRow? row = Saves.FirstOrDefault(s => s.Path == path);
        SelectedSave = row;
        row?.IsOpening = true;
        try
        {
            await Editor.OpenAsync(path);
        }
        finally
        {
            row?.IsOpening = false;
        }
    }

    [RelayCommand]
    private void Refresh()
    {
        Saves.Clear();
        About = AppInfo.About(session.Game);
        Editor.CheckGame();
        IReadOnlyList<SaveSummary>? found = session.ListSaves();
        HasGame = found is not null;
        if (found is null)
        {
            LauncherNotice = new(FASymbol.Help, "Wartales not found",
                "The editor reads items, skills and pictures from the installed game, so it needs it to open a save. Steam, GOG, Epic and Xbox installs are found on their own; for any other, choose the game's folder.",
                "Choose the Wartales folder...", ChooseGameFolderCommand);
            notifications.Report("Wartales install not found; choose its folder.", FAInfoBarSeverity.Warning);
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
                notifications.Notify("This is not a Wartales folder: pick the one that holds Wartales.exe and res.pak.", FAInfoBarSeverity.Warning);
                return;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "Could not write the settings");
            notifications.Notify("Could not keep the folder: " + e.Message, FAInfoBarSeverity.Error);
            return;
        }

        logger.LogInformation("Game folder chosen by the user");
        Refresh();
        notifications.Notify("Wartales found.", FAInfoBarSeverity.Success);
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
            notifications.Notify("Wartales install not found; use Browse.", FAInfoBarSeverity.Warning);
            return;
        }

        await dialogs.OpenFolderAsync(folder);
    }

    /// <summary>Puts what to say in a bug report on the clipboard: versions only, never a save's name, path or ids.</summary>
    [RelayCommand]
    private async Task CopyDiagnosticsAsync()
    {
        await dialogs.CopyTextAsync(AppInfo.Diagnostics(session.Game));
        notifications.Notify("Copied the versions to the clipboard.", FAInfoBarSeverity.Success);
    }
}
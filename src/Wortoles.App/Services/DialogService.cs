using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;

using FluentAvalonia.UI.Controls;

using Wortoles.App.Common;
using Wortoles.App.Controls;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Services;

/// <summary>Dialogs on the main window, found when needed because the service exists before the window does.</summary>
public sealed class DialogService : IDialogService
{
    private static Window? Owner => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public async Task<DiscardChoice> ConfirmDiscardAsync()
    {
        FAContentDialog dialog = new()
        {
            Title = "Unsaved changes",
            Content = "Save your changes before leaving this save?",
            PrimaryButtonText = "Save",
            SecondaryButtonText = "Discard",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
        };
        return await dialog.ShowAsync(Owner) switch
        {
            FAContentDialogResult.Primary => DiscardChoice.Save,
            FAContentDialogResult.Secondary => DiscardChoice.Discard,
            _ => DiscardChoice.Cancel,
        };
    }

    public async Task<bool> ConfirmExitAsync(string message)
    {
        FAContentDialog dialog = new()
        {
            Title = "Unexpected error",
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = "Continue",
            SecondaryButtonText = "Exit",
            DefaultButton = FAContentDialogButton.Primary,
        };
        return await dialog.ShowAsync(Owner) == FAContentDialogResult.Secondary;
    }

    public async Task<bool> PickItemAsync(AddItemViewModel dialog)
    {
        SearchPickerView view = new()
        {
            DataContext = dialog,
            Width = 500,
            ListHeight = 240,
            DetailHeight = 150,
            Extra = new AddItemFields { DataContext = dialog },
        };
        return await ShowPickerAsync("Add item", view, dialog);
    }

    public async Task<bool> PickAttachmentAsync(string title, AddItemViewModel dialog)
    {
        SearchPickerView view = new() { DataContext = dialog, Width = 500, DetailHeight = 150 };
        return await ShowPickerAsync(title, view, dialog);
    }

    public async Task<Trait?> PickTraitAsync(AddTraitViewModel dialog)
    {
        SearchPickerView view = new() { DataContext = dialog, Width = 420 };
        return await ShowPickerAsync(dialog.Title, view, dialog) ? dialog.Selected : null;
    }

    public async Task<bool> PickFighterAsync(AddFighterViewModel dialog)
    {
        SearchPickerView view = new() { DataContext = dialog, Width = 420, Extra = new AddFighterFields { DataContext = dialog } };
        return await ShowPickerAsync("Add fighter", view, dialog);
    }

    public async Task<bool> ConfirmRemoveFighterAsync(string name)
    {
        FAContentDialog dialog = new()
        {
            Title = $"Remove {name}?",
            Content = new TextBlock
            {
                Text = $"{name} leaves the party with everything they wear. To keep the equipment, take it off in Wartales first. The save file only changes when you save.",
                TextWrapping = TextWrapping.Wrap,
            },
            PrimaryButtonText = "Remove",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Close,
        };
        return await dialog.ShowAsync(Owner) == FAContentDialogResult.Primary;
    }

    public async Task<string?> BrowseSaveAsync()
    {
        if (Owner is not { } owner)
        {
            return null;
        }

        IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Wartales save",
            FileTypeFilter = [new FilePickerFileType("Wartales saves") { Patterns = ["*.dat"] }],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    public async Task OpenFolderAsync(string path)
    {
        if (Owner is { } owner)
        {
            await owner.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(path));
        }
    }

    public async Task<SaveBackup?> PickBackupAsync(BackupChoice open, IReadOnlyList<BackupChoice> backups)
    {
        ListBox list = new()
        {
            MaxHeight = 320,
            ItemsSource = backups,
            ItemTemplate = new FuncDataTemplate<BackupChoice>((c, _) => new ListRow { Title = c?.Title, Subtitle = c?.Subtitle }),
        };
        Border now = new() { Child = new ListRow { Title = open.Title, Subtitle = open.Subtitle } };
        now.Classes.Add("card");
        FAContentDialog dialog = new()
        {
            Title = "Restore a backup",
            Content = new StackPanel
            {
                Spacing = 8,
                Width = 460,
                Children =
                {
                    new TextBlock { Text = "A backup is the file as it was just before that save. Restoring replaces the open save with the one you pick; the file it replaces is kept as a backup.", TextWrapping = TextWrapping.Wrap },
                    now,
                    list,
                },
            },
            PrimaryButtonText = "Restore",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };
        list.SelectionChanged += (_, _) => dialog.IsPrimaryButtonEnabled = list.SelectedIndex >= 0;
        return await dialog.ShowAsync(Owner) == FAContentDialogResult.Primary ? backups[list.SelectedIndex].Backup : null;
    }

    public async Task CopyTextAsync(string text)
    {
        if (Owner?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    /// <summary>Shows a picker; "Add" only works once something is selected. True when the user confirmed.</summary>
    private static async Task<bool> ShowPickerAsync<T>(string title, SearchPickerView view, PickerViewModel<T> dialog) where T : class
    {
        FAContentDialog picker = new()
        {
            Title = title,
            Content = view,
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };
        dialog.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PickerViewModel<T>.HasSelection))
            {
                picker.IsPrimaryButtonEnabled = dialog.HasSelection;
            }
        };
        return await picker.ShowAsync(Owner) == FAContentDialogResult.Primary;
    }
}
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;

using FluentAvalonia.UI.Controls;

using Wortoles.App.Common;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Shell;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;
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
        return await ShowItemsAsync("Add item", dialog);
    }

    public async Task<bool> PickAttachmentAsync(string title, AddItemViewModel dialog)
    {
        return await ShowItemsAsync(title, dialog);
    }

    public async Task<Trait?> PickTraitAsync(AddTraitViewModel dialog)
    {
        SearchPickerView view = new() { DataContext = dialog, Width = 460 };
        return await ShowPickerAsync(dialog.Title, view, dialog) ? dialog.Selected : null;
    }

    public async Task<bool> PickFighterAsync(AddFighterViewModel dialog)
    {
        SearchPickerView view = new() { DataContext = dialog, Width = 460, Extra = new AddFighterFields { DataContext = dialog } };
        return await ShowPickerAsync("Add fighter", view, dialog);
    }

    public async Task<string?> RenameFighterAsync(string name)
    {
        TextBox box = new() { Text = name, MaxLength = UnitRules.MaxRenameLength };
        AutomationProperties.SetName(box, "Name");
        TextBlock problem = new() { Classes = { "secondary" }, TextWrapping = TextWrapping.Wrap };
        FAContentDialog dialog = new()
        {
            Title = $"Rename {name}",
            Content = new StackPanel { Spacing = 8, Children = { box, problem } },
            PrimaryButtonText = "Rename",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
        };
        void Check()
        {
            string? why = UnitRules.NameProblem(box.Text ?? string.Empty);
            problem.Text = why ?? $"{UnitRules.MinRenameLength} to {UnitRules.MaxRenameLength} characters, as in Wartales.";
            dialog.IsPrimaryButtonEnabled = why is null;
        }

        Check();
        box.TextChanged += (_, _) => Check();
        dialog.Opened += (_, _) =>
        {
            _ = box.Focus();
            box.SelectAll();
        };
        return await dialog.ShowAsync(Owner) == FAContentDialogResult.Primary ? box.Text : null;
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

    public async Task<string?> PickFolderAsync(string title)
    {
        if (Owner is not { } owner)
        {
            return null;
        }

        IReadOnlyList<IStorageFolder> folders = await owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title });
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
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
        RestoreBackupViewModel choice = new(open, backups);
        FAContentDialog dialog = new()
        {
            Title = "Restore a backup",
            Content = new RestoreBackupView { DataContext = choice },
            PrimaryButtonText = "Restore",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
        };
        choice.PropertyChanged += (_, _) => dialog.IsPrimaryButtonEnabled = choice.HasSelection;
        return await dialog.ShowAsync(Owner) == FAContentDialogResult.Primary ? choice.Selected?.Backup : null;
    }

    public async Task CopyTextAsync(string text)
    {
        if (Owner?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
        }
    }

    private static async Task<bool> ShowItemsAsync(string title, AddItemViewModel dialog)
    {
        // What the title and the buttons leave of a small window.
        double height = Math.Clamp((Owner?.ClientSize.Height ?? 0) - 208, 280, 520);
        return await ShowPickerAsync(title, new AddItemView { DataContext = dialog, Width = 850, Height = height }, dialog);
    }

    /// <summary>Shows a picker; "Add" only works once the picker says so. True when the user confirmed.</summary>
    private static async Task<bool> ShowPickerAsync<T>(string title, Control view, PickerViewModel<T> dialog) where T : class
    {
        FAContentDialog picker = new()
        {
            Title = title,
            Content = view,
            PrimaryButtonText = "Add",
            CloseButtonText = "Cancel",
            DefaultButton = FAContentDialogButton.Primary,
            IsPrimaryButtonEnabled = false,
            Resources = { ["ContentDialogMaxWidth"] = 900d },
        };
        dialog.PropertyChanged += (_, _) => picker.IsPrimaryButtonEnabled = dialog.CanAdd;
        return await picker.ShowAsync(Owner) == FAContentDialogResult.Primary;
    }
}
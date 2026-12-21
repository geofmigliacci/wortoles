using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

using FluentAvalonia.UI.Windowing;

using Wortoles.App.Services;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;

namespace Wortoles.App.Shell;

/// <summary>Shown after an error that closes the app.</summary>
public partial class CrashWindow : FAAppWindow
{
    private readonly Exception? error;

    /// <summary>Required by the XAML runtime loader / previewer.</summary>
    public CrashWindow()
    {
        InitializeComponent();
        TitleBar.ExtendsContentIntoTitleBar = true;
        TitleBar.Height = 48;
    }

    public CrashWindow(Exception? error)
        : this()
    {
        this.error = error;
        Message.Text = error?.Message;
    }

    private async void OnOpenLogFolder(object? sender, RoutedEventArgs e) => await Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(AppLog.Folder));

    private async void OnCopyDetails(object? sender, RoutedEventArgs e)
    {
        if (Clipboard is not { } clipboard)
        {
            return;
        }

        SaveLocator locator = new(new SettingsService());
        string? gameBuild = locator.FindGameDir() is { } dir ? locator.BuildId(dir) : null;
        await clipboard.SetTextAsync($"{AppInfo.Diagnostics(gameBuild)}\n\n{error}");
        CopyLabel.Text = "Copied";
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
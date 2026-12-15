using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Shell;

/// <summary>What the footer says and the toast shows. <see cref="Report"/> only sets the footer; <see cref="Notify"/> also raises a toast.</summary>
public partial class NotificationViewModel : ObservableObject
{
    private int toastId;

    [ObservableProperty] private string status = "Open a save to start.";
    [ObservableProperty] private FAInfoBarSeverity severity = FAInfoBarSeverity.Informational;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasToast))] private string? toast;
    [ObservableProperty] private FAInfoBarSeverity toastSeverity = FAInfoBarSeverity.Informational;

    /// <summary>The backups folder the toast offers to open; null for a toast without that button.</summary>
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasToastFolder))] private string? toastFolder;

    public bool HasToastFolder => ToastFolder is not null;

    public bool HasToast => Toast is not null;

    /// <summary>How long a success or info toast stays; warnings and errors stay until dismissed. One with a button stays twice as long, to leave time to click.</summary>
    public TimeSpan ToastTime { get; set; } = TimeSpan.FromSeconds(4);

    public void Report(string message, FAInfoBarSeverity level)
    {
        Status = message;
        Severity = level;
    }

    /// <summary>Reports the outcome of an action: the footer text plus a toast, which fades unless it is a warning or error, or <paramref name="stays"/>. With a <paramref name="folder"/>, the toast has a button that opens it.</summary>
    public void Notify(string message, FAInfoBarSeverity level, bool stays = false, string? folder = null)
    {
        Report(message, level);
        Toast = message;
        ToastSeverity = level;
        ToastFolder = folder;
        int id = ++toastId;
        if (!stays && level is FAInfoBarSeverity.Informational or FAInfoBarSeverity.Success)
        {
            _ = FadeToastAsync(id, folder is null ? ToastTime : 2 * ToastTime);
        }
    }

    private async Task FadeToastAsync(int id, TimeSpan time)
    {
        await Task.Delay(time);
        if (id == toastId)
        {
            Toast = null;
        }
    }

    [RelayCommand]
    private void DismissToast() => Toast = null;
}
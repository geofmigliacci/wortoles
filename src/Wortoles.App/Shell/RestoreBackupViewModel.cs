using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Services;

namespace Wortoles.App.Shell;

/// <summary>State of the "Restore a backup" dialog: the open save, to compare with, and the backups to pick one from.</summary>
public sealed partial class RestoreBackupViewModel(BackupChoice open, IReadOnlyList<BackupChoice> backups) : ObservableObject
{
    [ObservableProperty, NotifyPropertyChangedFor(nameof(HasSelection))] private BackupChoice? selected;

    public BackupChoice Open { get; } = open;
    public IReadOnlyList<BackupChoice> Backups { get; } = backups;
    public bool HasSelection => Selected is not null;
}
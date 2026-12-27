using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Services;

/// <summary>The questions the editor asks the user. View models depend on this, never on a window.</summary>
public interface IDialogService
{
    Task<DiscardChoice> ConfirmDiscardAsync();

    /// <summary>Shows an unexpected error; true when the user chose to exit rather than continue.</summary>
    Task<bool> ConfirmExitAsync(string message);

    /// <summary>Shows the add-item dialog; true when the user confirmed.</summary>
    Task<bool> PickItemAsync(AddItemViewModel dialog);

    /// <summary>Shows the dialog that picks an oil or a reinforcement; true when the user confirmed.</summary>
    Task<bool> PickAttachmentAsync(string title, AddItemViewModel dialog);

    /// <summary>Shows the add-trait dialog; the chosen trait, or null when the user cancelled.</summary>
    Task<Trait?> PickTraitAsync(AddTraitViewModel dialog);

    /// <summary>Shows the add-fighter dialog; true when the user confirmed.</summary>
    Task<bool> PickFighterAsync(AddFighterViewModel dialog);

    /// <summary>Asks for a fighter's new name; one the game takes, or null when the user cancelled.</summary>
    Task<string?> RenameFighterAsync(string name);

    /// <summary>Asks before a fighter is removed from the party; true when the user confirmed.</summary>
    Task<bool> ConfirmRemoveFighterAsync(string name);

    /// <summary>Asks for a save file; null when cancelled.</summary>
    Task<string?> BrowseSaveAsync();

    /// <summary>Asks for a folder; null when cancelled.</summary>
    Task<string?> PickFolderAsync(string title);

    /// <summary>Shows a folder in the system file explorer.</summary>
    Task OpenFolderAsync(string path);

    /// <summary>Lists the backups to choose one from, next to the open save for comparison; the chosen one, or null when the user cancelled.</summary>
    Task<SaveBackup?> PickBackupAsync(BackupChoice open, IReadOnlyList<BackupChoice> backups);

    /// <summary>Puts the text on the clipboard.</summary>
    Task CopyTextAsync(string text);
}
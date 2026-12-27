using Wortoles.Domain;

namespace Wortoles.App.Pages;

/// <summary>One editable part of a save (wallet, party, chest, Ways): loads from the campaign and edits it as the user goes. The editor loops over its sections, so a new part is a new class and a DI line.</summary>
public interface ISaveSection
{
    /// <summary>Raised after an edit, so the owner can refresh its dirty state.</summary>
    event Action? EditsChanged;

    /// <summary>Fills the section from <paramref name="campaign"/> and the game's <paramref name="catalog"/>, or empties it when both are null. The task ends when the section can be shown; slower enrichment (icons, game data) may continue in the background.</summary>
    Task LoadAsync(Campaign? campaign, GameCatalog? catalog);

    /// <summary>What the user has selected (player, fighter, tab), as an opaque value for <see cref="RestoreView"/>; null when there is nothing to keep.</summary>
    object? CaptureView() => null;

    /// <summary>Called after every load. Re-selects what <see cref="CaptureView"/> returned when the save was only read again; null for a save just opened. Anything that no longer exists is ignored.</summary>
    void RestoreView(object? state)
    {
    }
}
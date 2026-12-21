using Wortoles.Infrastructure.Stores;

namespace Wortoles.Infrastructure.Persistence.Storage;

public interface ISaveLocator
{
    /// <summary>The game's install folder: the one the user chose, else the first that Steam, GOG, Epic or the Xbox app has; null when none is found.</summary>
    string? FindGameDir();

    /// <summary>The store that installed the game in <paramref name="gameDir"/>, and its version there; <see cref="GameStore.ChosenFolder"/>, with no version, when no store knows that folder.</summary>
    GameInstall Install(string gameDir);
    IReadOnlyList<string> ListSaves(string gameDir);
}
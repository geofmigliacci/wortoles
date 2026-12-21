namespace Wortoles.Infrastructure.Persistence.Storage;

public interface ISaveLocator
{
    /// <summary>The game's install folder: the one the user chose, else the first that Steam, GOG, Epic or the Xbox app has; null when none is found.</summary>
    string? FindGameDir();

    /// <summary>The version the store gives the game installed in <paramref name="gameDir"/>, each store in its own way; null when no store knows that folder.</summary>
    string? BuildId(string gameDir);
    IReadOnlyList<string> ListSaves(string gameDir);
}
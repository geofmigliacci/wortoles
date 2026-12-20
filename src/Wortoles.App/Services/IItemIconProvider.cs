using Avalonia.Media;

using Wortoles.Domain;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Services;

/// <summary>Item and skill icons cut from the game's atlases, kept in memory.</summary>
public interface IItemIconProvider
{
    /// <summary>Cuts every icon the pages draw (items, skills, effects, stars, Ways), once. Done when a save opens, after its catalog is loaded, so the pages never decode an atlas.</summary>
    Task PreloadAsync(GameCatalog catalog);

    IImage? GetIcon(Item def);

    IImage? GetIcon(IconRef? icon);

    /// <summary>The game's background for an item of <paramref name="rarity"/> (1 uncommon, 2 rare, 3 legendary); null for common items or when the game is missing.</summary>
    IImage? GetRarityBackground(int rarity);

    /// <summary>The game's night landscape of the lycanthropes' region; null when the game or the picture is missing.</summary>
    IImage? GetNight();

    /// <summary>The game's picture of 1 to 3 stars; null for any other number.</summary>
    IImage? GetStars(int quality);
}
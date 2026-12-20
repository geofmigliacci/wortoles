using Avalonia.Media;

using Wortoles.Domain;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Services;

/// <summary>Item and skill icons cut from the game's atlases, kept in memory.</summary>
public interface IItemIconProvider
{
    /// <summary>Cuts every icon the pages draw (items, skills, effects, stars, Ways), once. Done when a save opens, after its catalog is loaded, so the pages never decode an atlas.
    /// Also reads the pictures of <paramref name="scenes"/>; any other one is read when a page first asks for it.</summary>
    Task PreloadAsync(GameCatalog catalog, IEnumerable<Scene> scenes);

    IImage? GetIcon(Item def);

    IImage? GetIcon(IconRef? icon);

    /// <summary>The game's background for an item of <paramref name="rarity"/> (1 uncommon, 2 rare, 3 legendary); null for common items or when the game is missing.</summary>
    IImage? GetRarityBackground(int rarity);

    /// <summary>A strip of one of the game's landscapes; null when the game or the picture is missing.</summary>
    IImage? GetScene(Scene scene);

    /// <summary>The game's picture of 1 to 3 stars; null for any other number.</summary>
    IImage? GetStars(int quality);
}
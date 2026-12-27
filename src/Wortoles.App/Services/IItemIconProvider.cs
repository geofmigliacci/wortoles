using Avalonia.Media;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Services;

/// <summary>The game's pictures: item and skill icons cut from its atlases and kept in memory, landscapes, and portraits drawn from its models.</summary>
public interface IItemIconProvider
{
    /// <summary>The game's mark for a rider: a horse's head.</summary>
    IImage? RiderMark { get; }

    /// <summary>The game's mark for a lycanthrope: a wolf's head, for the bear too.</summary>
    IImage? LycanthropeMark { get; }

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

    /// <summary>Draws a person's head or a horse, turned by <paramref name="turn"/> degrees, off the UI thread; null when the game is missing or its models have changed.</summary>
    Task<IImage?> DrawPortraitAsync(UnitLook look, float turn);

    /// <summary>Draws a person's face or a horse's head, small, for a list; off the UI thread, null as for <see cref="DrawPortraitAsync"/>.</summary>
    Task<IImage?> DrawHeadAsync(UnitLook look);
}
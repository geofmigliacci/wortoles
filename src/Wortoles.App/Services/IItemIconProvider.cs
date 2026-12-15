using Avalonia.Media;

using Wortoles.Domain;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Services;

/// <summary>Item and skill icons cut from the game's atlases, kept in memory. <see cref="GetIcon(string, IconRef?)"/> must run on the UI thread.</summary>
public interface IItemIconProvider
{
    /// <summary>Decodes every atlas the pages draw from (items, skills, Ways), once. Done when a save opens, after its catalog is loaded, so the pages only crop tiles afterwards.</summary>
    Task PreloadAsync(GameCatalog catalog);

    IImage? GetIcon(Item def);

    IImage? GetIcon(string key, IconRef? icon);

    /// <summary>The game's background for an item of <paramref name="rarity"/> (1 uncommon, 2 rare, 3 legendary); null for common items or when the game is missing.</summary>
    IImage? GetRarityBackground(int rarity);
}
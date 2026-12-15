using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData;

namespace Wortoles.App.Services;

/// <summary>
/// Cuts item icons out of the game's PNG atlases and keeps them in memory. <see cref="PreloadAsync"/> decodes every atlas once, off the UI thread, when a save opens;
/// <see cref="GetIcon(string, IconRef?)"/> then only crops a tile (and decodes the atlas itself if it was never preloaded). It creates a thread-affine <see cref="CroppedBitmap"/>, so it runs on the UI thread.
/// </summary>
public sealed class ItemIconProvider(IGameData data) : IItemIconProvider
{
    /// <summary>Three square tiles side by side: uncommon, rare, legendary.</summary>
    private const string RarityStrip = "ui/elements/RarityBackground.png";

    private readonly object gate = new();
    private readonly Dictionary<string, Bitmap?> atlases = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IImage?> tiles = new(StringComparer.Ordinal);

    public async Task PreloadAsync(GameCatalog catalog)
    {
        string[] files = [.. catalog.Items.Select(i => i.Icon)
            .Concat(catalog.Classes.SelectMany(c => c.Skills).Select(s => catalog.FindSkill(s.Skill)?.Icon))
            .Concat(catalog.Ways.SelectMany(w => w.Knowledge.Select(k => k.Icon).Prepend(w.Icon)))
            .OfType<IconRef>()
            .Select(i => i.File)
            .Append(RarityStrip)
            .Distinct()];
        await Task.Run(() =>
        {
            foreach (string file in files)
            {
                lock (gate)
                {
                    Atlas(file);
                }
            }
        });
    }

    public IImage? GetIcon(Item def) => GetIcon(def.Kind, def.Icon);

    /// <summary>The tile of <paramref name="icon"/>, cached under <paramref name="key"/> (an item kind, or any other unique name).</summary>
    public IImage? GetIcon(string key, IconRef? icon)
    {
        if (icon is null)
        {
            return null;
        }

        lock (gate)
        {
            if (tiles.TryGetValue(key, out IImage? cached))
            {
                return cached;
            }

            Bitmap? atlas = Atlas(icon.File);
            IImage? tile = null;
            if (atlas is not null && icon.X + icon.Width <= atlas.PixelSize.Width && icon.Y + icon.Height <= atlas.PixelSize.Height)
            {
                tile = new CroppedBitmap(atlas, new PixelRect(icon.X, icon.Y, icon.Width, icon.Height));
            }

            tiles[key] = tile;
            return tile;
        }
    }

    public IImage? GetRarityBackground(int rarity)
    {
        if (rarity is < 1 or > 3)
        {
            return null;
        }

        lock (gate)
        {
            if (Atlas(RarityStrip) is not { } strip)
            {
                return null;
            }

            int width = strip.PixelSize.Width / 3;
            return GetIcon("rarity:" + rarity, new IconRef(RarityStrip, (rarity - 1) * width, 0, width, strip.PixelSize.Height));
        }
    }

    private Bitmap? Atlas(string file)
    {
        if (atlases.TryGetValue(file, out Bitmap? bmp))
        {
            return bmp;
        }

        byte[]? png = data.ReadAtlas(file);
        if (png is not null)
        {
            using MemoryStream ms = new(png);
            bmp = new Bitmap(ms);
        }

        atlases[file] = bmp;
        return bmp;
    }
}
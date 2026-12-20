using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData;

namespace Wortoles.App.Services;

/// <summary>
/// Copies item icons out of the game's PNG atlases. An atlas is decoded, cut and released: kept whole, they are 250 MB of mostly unused pixels.
/// </summary>
public sealed class ItemIconProvider : IItemIconProvider
{
    /// <summary>Three square tiles side by side: uncommon, rare, legendary.</summary>
    private const string RarityStrip = "ui/elements/RarityBackground.png";
    private const string Interface = "ui/Icons/TXT_OW_UI_ICONS_48PX.png";

    /// <summary>One, two and three stars, as the rows QualityStar_1 to 3 of the game's <c>icon</c> sheet give them.</summary>
    private static readonly IconRef[] Stars = [new(Interface, 780, 531, 24, 42), new(Interface, 816, 528, 48, 48), new(Interface, 864, 528, 48, 48)];

    private readonly IGameData data;
    private readonly Dictionary<Scene, Lazy<IImage?>> scenes;
    private readonly object gate = new();
    private readonly Dictionary<IconRef, IImage?> tiles = [];
    private readonly HashSet<IconRef> portraits = [];
    private IImage?[]? rarities;

    public ItemIconProvider(IGameData data)
    {
        this.data = data;
        scenes = new()
        {
            [Scene.Night] = new(() => ReadScene("ui/loadingScreen/Keyart_Alazar2.png", 0.1, 0.4)),
            [Scene.Ride] = new(() => ReadScene("ui/loadingScreen/Keyart_Gosenberg3.png", 0.4, 0.7)),
        };
    }

    public Task PreloadAsync(GameCatalog catalog) => Task.Run(() =>
    {
        List<IconRef> beasts = [.. catalog.LycanthropeForms.Select(f => f.Icon).OfType<IconRef>()];
        lock (gate)
        {
            portraits.UnionWith(beasts);
        }

        Task pictures = Task.WhenAll(scenes.Values.Select(s => Task.Run(() => s.Value)));
        Cut(catalog.Items.Select(i => i.Icon)
            .Concat(catalog.Skills.SelectMany(s => s.Notes.Select(n => n.Icon).Prepend(s.Icon)))
            .Concat(Stars)
            .Concat(beasts)
            .Concat(catalog.Ways.SelectMany(w => w.Knowledge.Select(k => k.Icon).Prepend(w.Icon)))
            .OfType<IconRef>());
        pictures.Wait();
    });

    public IImage? GetIcon(Item def) => GetIcon(def.Icon);

    public IImage? GetIcon(IconRef? icon)
    {
        if (icon is null)
        {
            return null;
        }

        lock (gate)
        {
            Cut([icon]);
            return tiles[icon];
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
            if (rarities is null)
            {
                using Bitmap? strip = Decode(RarityStrip);
                int width = (strip?.PixelSize.Width ?? 0) / 3;
                rarities = [.. Enumerable.Range(0, 3).Select(i => strip is null ? null : Copy(strip, new PixelRect(i * width, 0, width, strip.PixelSize.Height)))];
            }

            return rarities[rarity - 1];
        }
    }

    public IImage? GetScene(Scene scene) => scenes[scene].Value;

    public IImage? GetStars(int quality) => quality is >= 1 and <= 3 ? GetIcon(Stars[quality - 1]) : null;

    private static Bitmap? Copy(Bitmap atlas, PixelRect area)
    {
        if (area.Width <= 0 || area.Height <= 0 || !new PixelRect(atlas.PixelSize).Contains(area))
        {
            return null;
        }

        using WriteableBitmap tile = new(area.Size, atlas.Dpi, atlas.Format, atlas.AlphaFormat);
        using ILockedFramebuffer pixels = tile.Lock();
        atlas.CopyPixels(area, pixels.Address, pixels.RowBytes * area.Height, pixels.RowBytes);
        return new Bitmap(pixels.Format, atlas.AlphaFormat ?? AlphaFormat.Premul, pixels.Address, area.Size, atlas.Dpi, pixels.RowBytes); // a WriteableBitmap cannot be scaled
    }

    /// <summary>The atlases draw 96 px per chest cell and the pages show at most 64: the smaller copy takes less than half the memory.</summary>
    private static Bitmap? Shrink(Bitmap? tile)
    {
        if (tile is null || tile.PixelSize.Width < 96)
        {
            return tile;
        }

        using (tile)
        {
            return tile.CreateScaledBitmap(new PixelSize(tile.PixelSize.Width * 2 / 3, tile.PixelSize.Height * 2 / 3), BitmapInterpolationMode.HighQuality);
        }
    }

    /// <summary>Cuts the icons not cut yet, decoding each atlas once.</summary>
    private void Cut(IEnumerable<IconRef> icons)
    {
        lock (gate)
        {
            foreach (IGrouping<string, IconRef> file in icons.Where(i => !tiles.ContainsKey(i)).Distinct().ToLookup(i => i.File))
            {
                using Bitmap? atlas = Decode(file.Key);
                foreach (IconRef icon in file)
                {
                    Bitmap? tile = atlas is null ? null : Copy(atlas, new PixelRect(icon.X, icon.Y, icon.Width, icon.Height));
                    tiles[icon] = portraits.Contains(icon) ? tile : Shrink(tile); // the head of a beast is shown large
                }
            }
        }
    }

    /// <summary>The part of a 4K loading screen between two heights (0 is the top, 1 the bottom), at the width of the widest sheet.</summary>
    private Bitmap? ReadScene(string file, double top, double bottom)
    {
        if (data.ReadAtlas(file) is not { } png)
        {
            return null;
        }

        using MemoryStream stream = new(png);
        using Bitmap scene = Bitmap.DecodeToWidth(stream, 1100);
        int height = scene.PixelSize.Height;
        return Copy(scene, new PixelRect(0, (int)(height * top), scene.PixelSize.Width, (int)(height * (bottom - top))));
    }

    private Bitmap? Decode(string file)
    {
        if (data.ReadAtlas(file) is not { } png)
        {
            return null;
        }

        using MemoryStream stream = new(png);
        return new Bitmap(stream);
    }
}
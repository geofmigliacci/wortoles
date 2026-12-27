using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

using Microsoft.Extensions.Logging;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Portraits;

namespace Wortoles.App.Services;

/// <summary>
/// Copies item icons out of the game's PNG atlases. An atlas is decoded, cut and released: kept whole, they are 250 MB of mostly unused pixels.
/// </summary>
public sealed class ItemIconProvider : IItemIconProvider, IDisposable
{
    /// <summary>Three square tiles side by side: uncommon, rare, legendary.</summary>
    private const string RarityStrip = "ui/elements/RarityBackground.png";

    /// <summary>Five landscapes, one above the other.</summary>
    private const string Regions = "ui/elements/newGame/regions.png";
    private const string Interface = "ui/Icons/TXT_OW_UI_ICONS_48PX.png";

    /// <summary>Twice the size the page shows it at, which smooths its edges.</summary>
    private const int PortraitSize = 640;

    /// <summary>A head in a list is 40 wide: sharp up to a screen at 300%.</summary>
    private const int HeadSize = 120;

    /// <summary>One, two and three stars, as the rows QualityStar_1 to 3 of the game's <c>icon</c> sheet give them.</summary>
    private static readonly IconRef[] Stars = [new(Interface, 780, 531, 24, 42), new(Interface, 816, 528, 48, 48), new(Interface, 864, 528, 48, 48)];

    private static readonly IconRef Rider = new(Interface, 480, 912, 48, 48);
    private static readonly IconRef Lycanthrope = new(Interface, 0, 912, 48, 48);

    /// <summary>Where the face is in a person's portrait.</summary>
    private static readonly PixelRect Face = new(109, 64, 422, 422);

    /// <summary>Where the head is in a horse's portrait.</summary>
    private static readonly PixelRect HorseHead = new(333, 0, 256, 256);

    private readonly IGameData data;
    private readonly PortraitRenderer renderer;
    private readonly Dictionary<Scene, Lazy<IImage?>> scenes;
    private readonly object gate = new();
    private readonly Dictionary<IconRef, IImage?> tiles = [];
    private readonly HashSet<IconRef> portraits = [];
    private IImage?[]? rarities;

    public ItemIconProvider(IGameData data, ILogger<ItemIconProvider> logger)
    {
        this.data = data;
        renderer = new PortraitRenderer(data, e => logger.LogWarning(e, "Portraits are drawn without the graphics card"));
        scenes = new()
        {
            [Scene.Countryside] = new(() => ReadScene(Regions, 0.01, 0.15)),
            [Scene.SnowyCastle] = new(() => ReadScene(Regions, 0.61, 0.75)),
            [Scene.Farm] = new(() => ReadScene(Regions, 0.81, 0.95)),
            [Scene.Night] = new(() => ReadScene("ui/loadingScreen/Keyart_Alazar2.png", 0.1, 0.4)),
            [Scene.Ride] = new(() => ReadScene("ui/loadingScreen/Keyart_Gosenberg3.png", 0.4, 0.7)),
            [Scene.Cliff] = new(() => ReadScene("ui/loadingScreen/keyart.jpg", 0.12, 0.42)),
            [Scene.WalledTown] = new(() => ReadScene("ui/loadingScreen/keyart_Gosenberg.jpg", 0.45, 0.75)),
            [Scene.Hood] = new(() => ReadScene("ui/elements/paths/crime.jpg", 0.28, 0.52, 0.8)),
            [Scene.Bay] = new(() => ReadScene("ui/loadingScreen/Keyart_Belerion.jpg", 0.42, 0.72)),
            [Scene.Swamp] = new(() => ReadScene("ui/loadingScreen/keyart_Harag.jpg", 0.32, 0.62)),
            [Scene.Mace] = new(() => ReadScene("ui/elements/paths/might.jpg", 0.32, 0.56, 0.8)),
            [Scene.Mountain] = new(() => ReadScene("ui/loadingScreen/Keyart_Alazar.jpg", 0.42, 0.72)),
            [Scene.BurningFields] = new(() => ReadScene("ui/loadingScreen/Keyart_Ormance.png", 0.35, 0.65)),
            [Scene.Cave] = new(() => ReadScene("ui/elements/paths/knowledge.jpg", 0.34, 0.6, 0.85)),
        };
    }

    public IImage? RiderMark => GetIcon(Rider);

    public IImage? LycanthropeMark => GetIcon(Lycanthrope);

    public Task PreloadAsync(GameCatalog catalog, IEnumerable<Scene> scenes) => Task.Run(() =>
    {
        List<IconRef> beasts = [.. catalog.LycanthropeForms.Select(f => f.Icon).OfType<IconRef>()];
        lock (gate)
        {
            portraits.UnionWith(beasts);
        }

        Task pictures = Task.Run(() =>
        {
            foreach (Scene scene in scenes.Distinct()) // one at a time: a 4K picture takes 30 MB while it is decoded
            {
                _ = GetScene(scene);
            }
        });
        Cut(catalog.Items.Select(i => i.Icon)
            .Concat(catalog.Skills.SelectMany(s => s.Notes.Select(n => n.Icon).Prepend(s.Icon)))
            .Concat(Stars)
            .Append(Rider)
            .Append(Lycanthrope)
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

    public Task<IImage?> DrawPortraitAsync(UnitLook look, float turn) => Task.Run(IImage? () => Draw(look, turn));

    public Task<IImage?> DrawHeadAsync(UnitLook look) => Task.Run(IImage? () =>
    {
        using Bitmap? portrait = Draw(look, 0);
        if (portrait is null)
        {
            return null;
        }

        using Bitmap? head = Copy(portrait, look is HorseLook ? HorseHead : Face);
        return head?.CreateScaledBitmap(new PixelSize(HeadSize, HeadSize), BitmapInterpolationMode.HighQuality);
    });

    public void Dispose() => renderer.Dispose();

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

    /// <summary>Null when the game is missing or its models have changed.</summary>
    private WriteableBitmap? Draw(UnitLook look, float turn)
    {
        try
        {
            if (renderer.Draw(look, turn, PortraitSize) is not { } pixels)
            {
                return null;
            }

            WriteableBitmap portrait = new(new PixelSize(PortraitSize, PortraitSize), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
            using ILockedFramebuffer target = portrait.Lock();
            for (int y = 0; y < PortraitSize; y++)
            {
                Marshal.Copy(pixels, y * PortraitSize * 4, target.Address + (y * target.RowBytes), PortraitSize * 4);
            }

            return portrait;
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or IndexOutOfRangeException)
        {
            return null; // the files of another version of the game; the look can still be edited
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

    /// <summary>The part of a picture between two heights (0 is the top, 1 the bottom), at about the width of the widest sheet. <paramref name="right"/> below 1 leaves out an empty right side.</summary>
    private Bitmap? ReadScene(string file, double top, double bottom, double right = 1)
    {
        if (data.ReadAtlas(file) is not { } png)
        {
            return null;
        }

        using MemoryStream stream = new(png);
        using Bitmap scene = Bitmap.DecodeToWidth(stream, (int)(1100 / right));
        int height = scene.PixelSize.Height;
        return Copy(scene, new PixelRect(0, (int)(height * top), (int)(scene.PixelSize.Width * right), (int)(height * (bottom - top))));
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
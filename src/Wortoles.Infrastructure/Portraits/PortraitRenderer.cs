using System.Numerics;

using Silk.NET.Core.Native;

using Wortoles.Domain.Units;
using Wortoles.Format.Models;
using Wortoles.Infrastructure.GameData;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>
/// Draws a head with the game's own models and pictures, which have no ready-made portrait: on the graphics card, or without one when that fails.
/// <paramref name="gpuFailed"/> is told why, once.
/// </summary>
public sealed class PortraitRenderer(IGameData data, Action<Exception>? gpuFailed = null) : IDisposable
{
    private const int TextureWidth = 512;
    private const string HeadJoint = "JNT_HeadJ";

    /// <summary>A hair model lies on its back, facing the side.</summary>
    private static readonly Matrix4x4 HairTurn =
        Matrix4x4.CreateFromQuaternion(new(-MathF.Sqrt(0.5f), 0, 0, MathF.Sqrt(0.5f))) * new Matrix4x4(0, 0, 1, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 0, 1);

    private readonly object gate = new();

    /// <summary>The files of the last scene: the next one mostly needs the same.</summary>
    private Dictionary<string, object?> files = [];
    private (Look Look, PortraitScene Scene)? last;
    private GpuPortraitCanvas? gpu;

    /// <summary>What draws on the "graphics card"; null for none. A test takes Windows' own software one, which every machine has.</summary>
    internal D3DDriverType? Driver { get; set; } = D3DDriverType.Hardware;

    /// <summary>
    /// The head, turned by <paramref name="turn"/> degrees from facing the viewer, on a transparent square of <paramref name="size"/> pixels, four
    /// bytes each (blue, green, red, alpha), the top row first. Null when the game or one of its models is missing.
    /// </summary>
    public byte[]? Draw(Look look, float turn, int size)
    {
        lock (gate)
        {
            if (last?.Look != look)
            {
                last = Scene(look) is { } built ? (look, built) : null;
            }

            return last is { Scene: { } scene } ? Draw(scene, turn, size) : null;
        }
    }

    public void Dispose() => gpu?.Dispose();

    private static Vector3 Color(int argb) => new Vector3((argb >> 16) & 255, (argb >> 8) & 255, argb & 255) / 255;

    /// <summary>ponytail: a card that fails once (unplugged, its driver updated) is not tried again until the app restarts.</summary>
    private byte[] Draw(PortraitScene scene, float turn, int size)
    {
        if (Driver is { } driver)
        {
            try
            {
                if (gpu?.Size != size)
                {
                    gpu?.Dispose();
                    gpu = null;
                    gpu = new GpuPortraitCanvas(driver, size);
                }

                return gpu.Draw(scene, turn);
            }
            catch (Exception e) // no card, no Direct3D, not Windows: whatever it is, the head can still be drawn
            {
                Driver = null;
                gpu?.Dispose();
                gpu = null;
                gpuFailed?.Invoke(e);
            }
        }

        return CpuPortraitCanvas.Draw(scene, turn, size);
    }

    private PortraitScene? Scene(Look look)
    {
        Dictionary<string, object?> old = files;
        files = [];
        string sex = look.Woman ? "W" : string.Empty;
        if (Model($"chars/Basemesh/ModelFace{look.Face + 1}{sex}.fbx", old) is not { } body || body.FindJoint(HeadJoint) is not { } head)
        {
            return null;
        }

        string mark = look.Woman ? "W" : "M";
        List<PortraitMark> marks = [];
        if (look.Tattoo > 0 && Texture($"chars/Face/Tattoo/Tattoo{look.Tattoo}_{mark}.png", old) is { } tattoo)
        {
            marks.Add(new PortraitMark(tattoo, Color(look.TattooColor)));
        }

        if (look.WarPaint > 0 && Texture($"chars/Face/Warpaint/{look.WarPaint}_{mark}.png", old) is { } paint)
        {
            marks.Add(new PortraitMark(paint, Color(look.WarPaintColor)));
        }

        List<PortraitPart> parts = [];
        void Add(HmdModel model, Matrix4x4 place, int color, string untinted, bool isHair)
        {
            foreach ((HmdMesh mesh, HmdPart part) in model.Meshes.SelectMany(m => m.Parts.Select(p => (m, p))))
            {
                if (Texture(part.Texture, old) is { } texture)
                {
                    Vector3 tint = part.Material.Contains(untinted, StringComparison.Ordinal) ? Vector3.One : Color(color) * PortraitScene.ColorStrength;
                    bool face = !isHair && part.Material.Contains("Face", StringComparison.Ordinal);
                    parts.Add(new PortraitPart(mesh, part, (isHair ? mesh.Place : Matrix4x4.Identity) * place, texture, tint, face ? marks : [], isHair));
                }
            }
        }

        Add(body, Matrix4x4.Identity, look.SkinColor, "Teeth", isHair: false);
        if (look.Hair != Look.Bald && Model($"chars/Hair/Hair{look.Hair + 1}{sex}.fbx", old) is { } hair)
        {
            Add(hair, HairTurn * Matrix4x4.CreateTranslation(head.Translation), look.HairColor, "Jewelry", isHair: true);
        }

        // A beard moves with a skeleton of its own, which can stand another way: its head goes on this one
        if (look.Beard >= 0 && Model($"chars/Hair/Beard{look.Beard + 1}.fbx", old) is { } beard
            && beard.FindJoint(HeadJoint) is { } chin && Matrix4x4.Invert(chin, out Matrix4x4 onHead))
        {
            Add(beard, onHead * head, look.HairColor, "Jewelry", isHair: true);
        }

        return new PortraitScene(head.Translation, parts);
    }

    private HmdModel? Model(string file, Dictionary<string, object?> old) => Load(file, old, HmdModel.Read);

    private DdsImage? Texture(string? file, Dictionary<string, object?> old) => file is null ? null : Load(file, old, b => DdsImage.Read(b, TextureWidth));

    private T? Load<T>(string file, Dictionary<string, object?> old, Func<byte[], T> read) where T : class
    {
        if (!files.TryGetValue(file, out object? value) && (!old.TryGetValue(file, out value) || value is null))
        {
            value = data.ReadAtlas(file) is { } bytes ? read(bytes) : null;
        }

        files[file] = value;
        return value as T;
    }
}
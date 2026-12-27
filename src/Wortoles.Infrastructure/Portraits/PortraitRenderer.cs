using System.Numerics;

using Silk.NET.Core.Native;

using Wortoles.Domain.Units;
using Wortoles.Format.Models;
using Wortoles.Infrastructure.GameData;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>
/// Draws a person's head or a whole horse with the game's own models and pictures, which have no ready-made portrait: on the graphics card, or without one when that fails.
/// <paramref name="gpuFailed"/> is told why, once.
/// </summary>
public sealed class PortraitRenderer(IGameData data, Action<Exception>? gpuFailed = null) : IDisposable
{
    private const int TextureWidth = 512;
    private const string HeadJoint = "JNT_HeadJ";

    /// <summary>The height of a picture of a head, in the game's metres.</summary>
    private const float HeadHeight = 0.42f;

    /// <summary>A hair model lies on its back, facing the side.</summary>
    private static readonly Matrix4x4 HairTurn =
        Matrix4x4.CreateFromQuaternion(new(-MathF.Sqrt(0.5f), 0, 0, MathF.Sqrt(0.5f))) * new Matrix4x4(0, 0, 1, 0, 0, 1, 0, 0, -1, 0, 0, 0, 0, 0, 0, 1);

    private readonly object gate = new();

    /// <summary>The files of the last scene: the next one mostly needs the same.</summary>
    private Dictionary<string, object?> files = [];
    private (UnitLook Look, PortraitScene Scene)? last;
    private GpuPortraitCanvas? gpu;

    /// <summary>What draws on the "graphics card"; null for none. A test takes Windows' own software one, which every machine has.</summary>
    internal D3DDriverType? Driver { get; set; } = D3DDriverType.Hardware;

    /// <summary>
    /// The head, turned by <paramref name="turn"/> degrees from facing the viewer, or the horse, from standing half sideways, on a transparent square of <paramref name="size"/> pixels, four
    /// bytes each (blue, green, red, alpha), the top row first. Null when the game or one of its models is missing.
    /// </summary>
    public byte[]? Draw(UnitLook look, float turn, int size)
    {
        lock (gate)
        {
            if (last?.Look != look)
            {
                Dictionary<string, object?> old = files;
                files = [];
                last = (look is HorseLook horse ? Horse(horse, old) : look is Look person ? Head(person, old) : null) is { } built ? (look, built) : null;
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
            catch (Exception e) // no card, no Direct3D, not Windows: whatever it is, it can still be drawn
            {
                Driver = null;
                gpu?.Dispose();
                gpu = null;
                gpuFailed?.Invoke(e);
            }
        }

        return CpuPortraitCanvas.Draw(scene, turn, size);
    }

    private PortraitScene? Horse(HorseLook look, Dictionary<string, object?> old)
    {
        if (Model(look.IsPony ? "chars/Horse/Model.fbx" : "chars/WarHorse/Model.fbx", old) is not { } model)
        {
            return null;
        }

        DdsImage? Laid(DdsImage? under, string top, string strength) =>
            under is not null && Texture(top, old) is { } color && Texture(strength, old) is { } where ? under.Under(color, where) : under;

        const string Folder = "chars/WarHorse/WarHorse";
        string Coat(int number) => $"{Folder}{number}_Albedo_1K.png";
        string Mane(int number) => $"{Folder}Hair{number}_Albedo_256.png";
        DdsImage? coat;
        DdsImage? mane;
        if (look.IsPony)
        {
            coat = Texture($"chars/Horse/Horse{look.Coat:00}_Albedo_1K.png", old);
            mane = Texture($"chars/Horse/Horse{look.Coat:00}_Fur_Albedo_1K.png", old);
        }
        else
        {
            coat = Texture(Coat(look.Coat), old);
            mane = Texture(Mane(look.Coat), old);
            if (look.Pattern > 0)
            {
                coat = Laid(coat, Coat(look.PatternColor), $"{Folder}_PintoMask{look.Pattern}_1K.png");
                mane = Laid(mane, Mane(look.PatternColor), $"{Folder}Hair_PintoMask_256.png");
            }

            // The marks show the white coat
            coat = look.FaceMark > 0 ? Laid(coat, Coat(1), $"{Folder}_FaceMark{look.FaceMark}_1K.png") : coat;
            coat = look.LegMark > 0 ? Laid(coat, Coat(1), $"{Folder}_LegsMark{look.LegMark}_1K.png") : coat;
        }

        // Half sideways; a pony's model already lies across
        Matrix4x4 place = Matrix4x4.CreateRotationY((look.IsPony ? -45 : 45) * MathF.PI / 180);
        List<PortraitPart> parts = [];
        foreach ((HmdMesh mesh, HmdPart part) in model.Meshes.SelectMany(m => m.Parts.Select(p => (m, p))))
        {
            (DdsImage? texture, float strength, bool isHair) = part.Material switch
            {
                "Mat_WarHorse" or "Mat_Horse1" => (coat, PortraitScene.ColorStrength, false),
                "Mat_WarHorseHair" or "Mat_Horse_Fur1" => (mane, PortraitScene.ColorStrength, true),
                _ => (Texture(part.Texture, old), 1, true), // the harness
            };
            if (texture is not null)
            {
                parts.Add(new PortraitPart(mesh, part, place, texture, new Vector3(strength), [], isHair));
            }
        }

        if (parts.Count == 0)
        {
            return null;
        }

        // As large as fits whichever way it is turned
        Vector3[] corners = [.. parts.Select(p => p.Mesh).Distinct().SelectMany(m => m.Positions).Select(p => Vector3.Transform(p, place))];
        Vector3 middle = (corners.Aggregate(Vector3.Min) + corners.Aggregate(Vector3.Max)) / 2;
        return new PortraitScene(middle, corners.Max(c => new Vector2(c.X - middle.X, c.Z - middle.Z).Length()) * 2.05f, parts);
    }

    private PortraitScene? Head(Look look, Dictionary<string, object?> old)
    {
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

        return new PortraitScene(head.Translation + new Vector3(0, 0.075f, 0), HeadHeight, parts);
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
using System.Numerics;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>
/// A head to draw, seen from +z with +y up, and what both ways of drawing it agree on. <paramref name="Joint"/> is where it turns.
/// ponytail: the light and the strength of the colours are matched by eye, not taken from the game's shaders.
/// </summary>
internal sealed record PortraitScene(Vector3 Joint, IReadOnlyList<PortraitPart> Parts)
{
    /// <summary>The height of what the picture shows, in the game's metres.</summary>
    public const float View = 0.42f;

    public const float ColorStrength = 1.25f;
    public const float Shade = 0.38f;
    public const float Glow = 0.75f;

    /// <summary>Hair with less alpha is a hole.</summary>
    public const float Cutout = 0.45f;

    public static readonly Vector3 Light = Vector3.Normalize(new(0.35f, 0.45f, 0.82f));

    /// <summary>The height of the middle of the picture.</summary>
    public float Centre => Joint.Y + 0.075f;

    /// <summary>Turns the head by some degrees from facing the viewer.</summary>
    public Matrix4x4 Turned(float degrees) => Matrix4x4.CreateRotationY(degrees * MathF.PI / 180, Joint);
}
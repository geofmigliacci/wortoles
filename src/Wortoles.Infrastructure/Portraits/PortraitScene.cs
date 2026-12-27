using System.Numerics;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>
/// A head or a horse to draw, seen from +z with +y up, and what both ways of drawing it agree on. It turns around <paramref name="Middle"/>, the
/// middle of the picture, whose height is <paramref name="View"/> in the game's metres.
/// ponytail: the light and the strength of the colours are matched by eye, not taken from the game's shaders.
/// </summary>
internal sealed record PortraitScene(Vector3 Middle, float View, IReadOnlyList<PortraitPart> Parts)
{
    public const float ColorStrength = 1.25f;
    public const float Shade = 0.38f;
    public const float Glow = 0.75f;

    /// <summary>Hair with less alpha is a hole.</summary>
    public const float Cutout = 0.45f;

    public static readonly Vector3 Light = Vector3.Normalize(new(0.35f, 0.45f, 0.82f));

    /// <summary>Turns it by some degrees from facing the viewer.</summary>
    public Matrix4x4 Turned(float degrees) => Matrix4x4.CreateRotationY(degrees * MathF.PI / 180, Middle);
}
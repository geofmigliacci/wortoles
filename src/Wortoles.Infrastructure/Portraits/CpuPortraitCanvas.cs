using System.Numerics;

using Wortoles.Format.Models;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>Draws a head or a horse without a graphics card, pixel by pixel.</summary>
internal static class CpuPortraitCanvas
{
    /// <summary>As <see cref="PortraitRenderer.Draw"/>.</summary>
    public static byte[] Draw(PortraitScene scene, float turn, int size)
    {
        Canvas canvas = new(size, scene.Middle.Y, scene.View);
        Matrix4x4 view = scene.Turned(turn);
        foreach (PortraitPart part in scene.Parts)
        {
            canvas.Draw(part, part.Place * view);
        }

        return canvas.Pixels;
    }

    /// <summary>The nearest surface wins.</summary>
    private sealed class Canvas(int size, float centre, float view)
    {
        private readonly float[] depths = [.. Enumerable.Repeat(float.NegativeInfinity, size * size)];

        public byte[] Pixels { get; } = new byte[size * size * 4];

        public void Draw(PortraitPart part, Matrix4x4 place)
        {
            HmdMesh mesh = part.Mesh;
            IReadOnlyList<int> triangles = part.Part.Triangles;
            for (int i = 0; i + 2 < triangles.Count; i += 3)
            {
                (int a, int b, int c) = (triangles[i], triangles[i + 1], triangles[i + 2]);
                Vector3 pa = OnPicture(Vector3.Transform(mesh.Positions[a], place));
                Vector3 pb = OnPicture(Vector3.Transform(mesh.Positions[b], place));
                Vector3 pc = OnPicture(Vector3.Transform(mesh.Positions[c], place));
                float area = ((pb.Y - pc.Y) * (pa.X - pc.X)) + ((pc.X - pb.X) * (pa.Y - pc.Y));
                if (MathF.Abs(area) < 1e-9f)
                {
                    continue;
                }

                (int left, int right) = Span(pa.X, pb.X, pc.X);
                (int top, int bottom) = Span(pa.Y, pb.Y, pc.Y);
                for (int y = top; y <= bottom; y++)
                {
                    for (int x = left; x <= right; x++)
                    {
                        float wa = (((pb.Y - pc.Y) * (x - pc.X)) + ((pc.X - pb.X) * (y - pc.Y))) / area;
                        float wb = (((pc.Y - pa.Y) * (x - pc.X)) + ((pa.X - pc.X) * (y - pc.Y))) / area;
                        float wc = 1 - wa - wb;
                        float depth = (wa * pa.Z) + (wb * pb.Z) + (wc * pc.Z);
                        int at = (y * size) + x;
                        if (wa < -1e-5f || wb < -1e-5f || wc < -1e-5f || depth <= depths[at])
                        {
                            continue;
                        }

                        Vector2 uv = (wa * mesh.Uvs[a]) + (wb * mesh.Uvs[b]) + (wc * mesh.Uvs[c]);
                        Vector4 texel = Sample(part.Texture, uv);
                        if (part.IsHair && texel.W <= PortraitScene.Cutout)
                        {
                            continue;
                        }

                        Vector3 color = Vector3.Min(new Vector3(texel.X, texel.Y, texel.Z) * part.Tint, Vector3.One);
                        foreach (PortraitMark mark in part.Marks)
                        {
                            color = Vector3.Lerp(color, mark.Color, Sample(mark.Texture, uv).X);
                        }

                        Vector3 normal = Vector3.TransformNormal((wa * mesh.Normals[a]) + (wb * mesh.Normals[b]) + (wc * mesh.Normals[c]), place);
                        float lit = Vector3.Dot(Vector3.Normalize(normal), PortraitScene.Light);
                        lit = PortraitScene.Shade + (PortraitScene.Glow * (part.IsHair ? MathF.Abs(lit) : MathF.Max(0, lit))); // a lock of hair is a sheet with two sides
                        Set(at, color * lit);
                        depths[at] = depth;
                    }
                }
            }
        }

        private static Vector4 Sample(DdsImage image, Vector2 uv)
        {
            int x = Math.Min((int)((uv.X - MathF.Floor(uv.X)) * image.Width), image.Width - 1);
            int y = Math.Min((int)((uv.Y - MathF.Floor(uv.Y)) * image.Height), image.Height - 1);
            ReadOnlySpan<byte> p = image.Rgba.Slice(((y * image.Width) + x) * 4, 4);
            return new Vector4(p[0], p[1], p[2], p[3]) / 255;
        }

        private void Set(int at, Vector3 color)
        {
            color = Vector3.Clamp(color, Vector3.Zero, Vector3.One) * 255;
            Pixels[at * 4] = (byte)color.Z;
            Pixels[(at * 4) + 1] = (byte)color.Y;
            Pixels[(at * 4) + 2] = (byte)color.X;
            Pixels[(at * 4) + 3] = 255;
        }

        private Vector3 OnPicture(Vector3 p) => new((size / 2f) + (p.X * size / view), (size / 2f) - ((p.Y - centre) * size / view), p.Z);

        private (int First, int Last) Span(float a, float b, float c) =>
            ((int)MathF.Max(0, MathF.Floor(MathF.Min(a, MathF.Min(b, c)))), (int)MathF.Min(size - 1, MathF.Ceiling(MathF.Max(a, MathF.Max(b, c)))));
    }
}
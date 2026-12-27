using System.Numerics;

using Wortoles.Format.Models;

namespace Wortoles.Infrastructure.Portraits;

/// <summary>
/// The triangles of a <see cref="PortraitScene"/> that share a picture. <paramref name="Tint"/> colours it, <paramref name="Marks"/> are the tattoo and
/// the war paint laid over it, and hair is cut out along the picture's holes.
/// </summary>
internal sealed record PortraitPart(HmdMesh Mesh, HmdPart Part, Matrix4x4 Place, DdsImage Texture, Vector3 Tint, IReadOnlyList<PortraitMark> Marks, bool IsHair);
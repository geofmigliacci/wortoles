using System.Numerics;

namespace Wortoles.Format.Models;

/// <summary>A mesh of a <see cref="HmdModel"/>. <paramref name="Place"/> puts its vertices in the model.</summary>
public sealed record HmdMesh(Matrix4x4 Place, Vector3[] Positions, Vector3[] Normals, Vector2[] Uvs, IReadOnlyList<HmdPart> Parts);
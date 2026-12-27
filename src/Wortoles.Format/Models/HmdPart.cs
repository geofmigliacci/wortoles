namespace Wortoles.Format.Models;

/// <summary>The triangles of a mesh that share a material: three indexes into the mesh's vertices each. <paramref name="Texture"/> is a file of the game.</summary>
public sealed record HmdPart(string Material, string? Texture, IReadOnlyList<int> Triangles);
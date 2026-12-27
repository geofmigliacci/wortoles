using System.Numerics;

using Wortoles.Format.Models;

namespace Wortoles.Infrastructure.Heads;

/// <summary>A tattoo or a war paint: the red of <paramref name="Texture"/> says how much of <paramref name="Color"/> there is.</summary>
internal sealed record HeadMark(DdsImage Texture, Vector3 Color);
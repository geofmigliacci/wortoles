namespace Wortoles.Domain.GameData;

/// <summary>Where an item's icon lives: a tile in a PNG atlas, in pixels.</summary>
public sealed record IconRef(string File, int X, int Y, int Width, int Height);
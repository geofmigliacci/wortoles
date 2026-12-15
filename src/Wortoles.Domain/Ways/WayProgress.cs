namespace Wortoles.Domain.Ways;

/// <summary>A Way's progress for one player (<c>pathInfo</c>): level 1-12, xp inside the level, and whether the game marked it completed.</summary>
public sealed record WayProgress(string Id, int Level, int Xp, bool Completed);
namespace Wortoles.Domain.GameData;

/// <summary>A challenge (<c>counter</c> sheet) of a Way. <c>Tier</c> is the Way xp it gives (1-4); <c>Target</c> is the count to reach. <c>Steps</c> marks the troop challenges that count in growing steps (they do not follow the plain complete-and-restart rule).</summary>
public sealed record Challenge(string Id, int Tier, string Name, string? Description, int Target, bool Steps = false);
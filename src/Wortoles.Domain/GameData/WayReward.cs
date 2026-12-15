namespace Wortoles.Domain.GameData;

/// <summary>What reaching a Way level gives (the Way's <c>constant</c> bonuses): a title and/or the text of its bonuses.</summary>
public sealed record WayReward(int Level, string? Title, string? Text, string? BonusId = null, double? Value = null);
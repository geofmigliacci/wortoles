namespace Wortoles.Domain.GameData;

/// <summary>A base bonus of an item: <c>Value</c> and <c>UpValue</c> as stored in the game's <c>baseBonus</c> list.</summary>
public sealed record ItemStat(string Attribute, double Value, double UpValue);
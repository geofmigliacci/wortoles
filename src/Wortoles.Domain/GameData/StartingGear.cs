namespace Wortoles.Domain.GameData;

/// <summary>The items the game gives a new fighter of a class, as item kinds.</summary>
public sealed record StartingGear(string? Weapon, string? Armor, string? LeftHand);
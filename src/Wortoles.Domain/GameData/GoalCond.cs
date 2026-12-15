namespace Wortoles.Domain.GameData;

/// <summary>One condition of a goal (the game's <c>Unit_Unit_Hit</c>, <c>Unit_Status</c>...) with its number and the conditions nested in it.</summary>
public sealed record GoalCond(string Kind, double? Val, IReadOnlyList<GoalCond> Sub);
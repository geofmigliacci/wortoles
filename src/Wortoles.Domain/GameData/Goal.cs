namespace Wortoles.Domain.GameData;

/// <summary>A goal of the game's <c>goal</c> sheet (a class objective such as <c>HorsemanSkilltree11</c>): the conditions that complete it.</summary>
public sealed record Goal(string Id, IReadOnlyList<GoalCond> Conds);
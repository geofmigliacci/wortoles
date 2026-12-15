using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>A Cavalier skill to keep unlocked. <c>Goal</c> is the objective that unlocks it and <c>Upgrade</c> the objective the game starts once it is done, so completing the rider's current <c>Goal</c> can follow the game.</summary>
public sealed record CavalierSkill(string Skill, string? Goal = null, Goal? Upgrade = null);
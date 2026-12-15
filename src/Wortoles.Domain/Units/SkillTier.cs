using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>The skills a class offers at one level; level 0 holds the starting skills, of which several can be had. For a rider's <see cref="Cavalier"/> it is a row of the screen.</summary>
public sealed record SkillTier(int Level, IReadOnlyList<Skill> Skills);
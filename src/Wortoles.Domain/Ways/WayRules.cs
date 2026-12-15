using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Ways;

/// <summary>The game's rules for Way points (the game has no name for them; its Knowledge points are the wallet's), derived from saves: a Way gives one point per level above 1, plus one when completed.</summary>
public static class WayRules
{
    public const int MaxLevel = 12;

    /// <summary>The reason <see cref="WhyNotLearn"/> gives when every point is spent.</summary>
    public const string NoPointLeft = "No Way point left";

    public static readonly string[] Ids = ["PathMight", "PathTrade", "PathCrime", "PathMystery"];

    public static int Points(int level, bool completed) => Math.Max(0, level - 1) + (completed ? 1 : 0);

    /// <summary>Xp needed to leave <paramref name="level"/>: 5 x level (the game's PathXpBase and PathXpNext).</summary>
    public static int XpToNext(int level) => 5 * level;

    /// <summary>
    /// Null when <paramref name="knowledge"/> may be learned, otherwise why not. <paramref name="elsewhere"/> names a required knowledge the Way does not teach.
    /// </summary>
    public static string? WhyNotLearn(Way way, Knowledge knowledge, IReadOnlyCollection<string> learnt, WayProgress progress, Func<string, string>? elsewhere = null)
    {
        if (learnt.Contains(knowledge.Id))
        {
            return "Already learned";
        }

        string? missing = knowledge.Require.FirstOrDefault(r => !learnt.Contains(r));
        if (missing is not null)
        {
            string name = way.Knowledge.FirstOrDefault(k => k.Id == missing)?.Name ?? elsewhere?.Invoke(missing) ?? missing;
            return $"Requires {name}";
        }

        return Spent(way, learnt) >= Points(progress.Level, progress.Completed) ? NoPointLeft : null;
    }

    /// <summary>Null when <paramref name="knowledge"/> may be forgotten, otherwise why not.</summary>
    public static string? WhyNotForget(Way way, Knowledge knowledge, IReadOnlyCollection<string> learnt)
    {
        Knowledge? dependent = way.Knowledge.FirstOrDefault(k => learnt.Contains(k.Id) && k.Require.Contains(knowledge.Id));
        return dependent is null ? null : $"{dependent.Name} needs it";
    }

    /// <summary>
    /// What typing <paramref name="typed"/> as a challenge's progress means in the game: each time it reaches <paramref name="target"/> the challenge is
    /// completed (the Way gets <paramref name="tier"/> xp) and starts again. Returns the progress left and the xp gained.
    /// </summary>
    public static (int Current, int Completions, int Xp) Complete(int typed, int target, int tier)
    {
        if (target <= 0 || typed < target)
        {
            return (typed, 0, 0);
        }

        int done = typed / target;
        return (typed - (done * target), done, done * tier);
    }

    /// <summary>Adds xp to a Way: every <c>5 x level</c> xp is a level, up to <see cref="MaxLevel"/> where the rest just stays as xp.</summary>
    public static (int Level, int Xp) AddXp(int level, int xp, int gained)
    {
        int total = xp + gained;
        while (level < MaxLevel && total >= XpToNext(level))
        {
            total -= XpToNext(level);
            level++;
        }

        return (level, total);
    }

    public static int Spent(Way way, IReadOnlyCollection<string> learnt) => way.Knowledge.Count(k => learnt.Contains(k.Id));
}
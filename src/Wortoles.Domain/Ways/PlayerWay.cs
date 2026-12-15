using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;

namespace Wortoles.Domain.Ways;

/// <summary>One Way of one player: level and xp, challenges and the knowledge it teaches.</summary>
public sealed class PlayerWay
{
    private readonly Player player;
    private readonly GameCatalog data;
    private int level;
    private int xp;
    private bool completed;

    internal PlayerWay(Player player, GameCatalog data, Way way, int level, int xp, bool completed)
    {
        this.player = player;
        this.data = data;
        Way = way;
        this.level = level;
        this.xp = xp;
        this.completed = completed;
    }

    public string Id => Way.Id;
    public string Name => Way.Name;
    public string? Description => Way.Description;
    public IconRef? Icon => Way.Icon;

    /// <summary>The knowledge the Way teaches.</summary>
    public IReadOnlyList<Knowledge> Knowledge => Way.Knowledge;

    /// <summary>What reaching each level gives.</summary>
    public IReadOnlyList<WayReward> Rewards => Way.Rewards;

    /// <summary>Whether the Way's final quest is done, which gives the last Way point. Only at the last level.</summary>
    public bool Completed
    {
        get => completed;
        set
        {
            if (value != completed && WhyNotToggleCompleted is { } why)
            {
                throw new InvalidOperationException(why);
            }

            completed = value;
        }
    }

    /// <summary>Why <see cref="Completed"/> cannot be flipped; null when it can.</summary>
    public string? WhyNotToggleCompleted => Completed
        ? Spent > WayRules.Points(Level, false) ? "Forget a knowledge first: it uses the completion point" : null
        : Level < WayRules.MaxLevel ? $"Needs level {WayRules.MaxLevel}" : null;

    public IReadOnlyList<PlayerChallenge> Challenges { get; internal set; } = [];

    /// <summary>1-12, and 12 once completed. The xp inside the level is capped to what the new level allows.</summary>
    public int Level
    {
        get => level;
        set
        {
            int lowest = Completed ? WayRules.MaxLevel : 1;
            if (value < lowest || value > WayRules.MaxLevel)
            {
                throw new ArgumentOutOfRangeException(nameof(value), $"{lowest}..{WayRules.MaxLevel}");
            }

            level = value;
            xp = Math.Min(xp, XpMax);
        }
    }

    /// <summary>Xp inside the level: below what the level needs, any value at the last level.</summary>
    public int Xp
    {
        get => xp;
        set => xp = value >= 0 && value <= XpMax ? value : throw new ArgumentOutOfRangeException(nameof(value), $"0..{XpMax}");
    }

    /// <summary>Xp needed to leave the current level; null at the last level.</summary>
    public int? XpToNext => Level < WayRules.MaxLevel ? WayRules.XpToNext(Level) : null;

    public int XpMax => XpToNext - 1 ?? 100_000;

    /// <summary>Way points spent in this Way.</summary>
    public int Spent => WayRules.Spent(Way, player.Learnt);

    public int PointsLeft => WayRules.Points(Level, Completed) - Spent;

    /// <summary>The lowest level that still pays for what is learned (one point per level above 1); a completed Way stays at the last one.</summary>
    public int MinLevel => Completed ? WayRules.MaxLevel : Math.Max(1, Spent + 1);

    internal Way Way { get; }

    public bool IsLearned(Knowledge knowledge) => player.Learnt.Contains(knowledge.Id);

    public string? WhyNotLearn(Knowledge knowledge) => WayRules.WhyNotLearn(Way, knowledge, player.Learnt, new WayProgress(Id, Level, Xp, Completed), Elsewhere);

    public string? WhyNotForget(Knowledge knowledge) => WayRules.WhyNotForget(Way, knowledge, player.Learnt);

    public void Learn(Knowledge knowledge)
    {
        if (WhyNotLearn(knowledge) is { } why)
        {
            throw new InvalidOperationException(why);
        }

        player.SetLearnt([.. player.Learnt, knowledge.Id]);
    }

    public void Forget(Knowledge knowledge)
    {
        if (WhyNotForget(knowledge) is { } why)
        {
            throw new InvalidOperationException(why);
        }

        player.SetLearnt([.. player.Learnt.Where(id => id != knowledge.Id)]);
    }

    /// <summary>Adds xp, levelling up like the game does.</summary>
    public void GainXp(int gained)
    {
        (int newLevel, int newXp) = WayRules.AddXp(Level, Xp, gained);
        level = newLevel;
        xp = Math.Min(newXp, XpMax);
    }

    /// <summary>What a Way requires but does not teach is a knowledge of the Compendium.</summary>
    private string Elsewhere(string id) => $"{data.Find(id)?.Name ?? id} (Compendium, {CompendiumRules.KnowledgeTool} tab)";
}
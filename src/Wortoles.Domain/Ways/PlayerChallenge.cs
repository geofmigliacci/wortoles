using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Ways;

/// <summary>A challenge of a Way: the progress the game shows and the lifetime total.</summary>
public sealed class PlayerChallenge
{
    private readonly PlayerWay way;

    internal PlayerChallenge(PlayerWay way, Challenge challenge, int? current, int total)
    {
        this.way = way;
        Challenge = challenge;
        HasCounter = current is not null;
        Current = current ?? 0;
        Total = total;
    }

    public string Name => Challenge.Name;
    public string? Description => Challenge.Description;

    /// <summary>The Way xp it gives, 1-4.</summary>
    public int Tier => Challenge.Tier;

    /// <summary>The count to reach.</summary>
    public int Target => Challenge.Target;

    /// <summary>A troop challenge that counts in growing steps, not completing and restarting.</summary>
    public bool CountsInSteps => Challenge.Steps;

    /// <summary>The Way xp the completions made here have given.</summary>
    public int PointsEarned => Completions * Challenge.Tier;

    /// <summary>False when the save has not started counting it (the game creates the counter on first progress).</summary>
    public bool HasCounter { get; }

    public int Current { get; private set; }
    public int Total { get; private set; }

    /// <summary>How many times progress made here completed it.</summary>
    public int Completions { get; private set; }

    internal Challenge Challenge { get; }

    /// <summary>
    /// Sets the progress as the game would count it: what is added goes on the lifetime total, and reaching the target completes the
    /// challenge, gives the Way its tier xp and starts it again.
    /// </summary>
    public void Advance(int progress)
    {
        if (progress is < 0 or > 1_000_000)
        {
            throw new ArgumentOutOfRangeException(nameof(progress), "0..1000000");
        }

        if (!HasCounter)
        {
            throw new NotSupportedException($"This save has no counter for {Challenge.Id} yet (the game creates it on first progress).");
        }

        Total += Math.Max(0, progress - Current);
        Current = progress;
        if (Challenge.Steps)
        {
            return;
        }

        (int rest, int done, int xp) = WayRules.Complete(progress, Challenge.Target, Challenge.Tier);
        if (done > 0)
        {
            Completions += done;
            Current = rest;
            way.GainXp(xp);
        }
    }
}
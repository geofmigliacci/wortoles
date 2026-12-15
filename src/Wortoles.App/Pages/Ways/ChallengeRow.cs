using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.Domain.Ways;

namespace Wortoles.App.Pages.Ways;

/// <summary>A challenge of a Way. <c>HasCounter</c> is false when the save has not started counting it (the game creates the counter on first progress).</summary>
public sealed class ChallengeRow(PlayerChallenge challenge, Action edited) : ObservableObject
{
    public bool HasCounter => challenge.HasCounter;
    public string Name => challenge.Name;
    public string? Description => challenge.Description;
    public string TierText => "Tier " + new string('I', Math.Clamp(challenge.Tier, 1, 4)).Replace("IIII", "IV", StringComparison.Ordinal);
    public string? Note => challenge.Completions > 0 ? $"Completed {challenge.Completions}x: +{challenge.PointsEarned} XP" : challenge.CountsInSteps ? "Counts in steps; the game decides when it gives XP" : null;

    /// <summary>False for a challenge that counts in growing steps: its target is only the first one, so "98/2" would look wrong.</summary>
    public bool HasGoal => !challenge.CountsInSteps && challenge.Target > 0;
    public string Text => $"{Current}/{challenge.Target}";
    public double Percent => HasGoal ? Math.Min(100, 100.0 * Current / challenge.Target) : 0;

    public int Current
    {
        get => challenge.Current;
        set
        {
            int wanted = Math.Clamp(value, 0, 1_000_000);
            if (!HasCounter || wanted == challenge.Current)
            {
                return;
            }

            challenge.Advance(wanted);
            foreach (string property in new[] { nameof(Current), nameof(Text), nameof(Percent), nameof(Note) })
            {
                OnPropertyChanged(property);
            }

            edited();
        }
    }
}
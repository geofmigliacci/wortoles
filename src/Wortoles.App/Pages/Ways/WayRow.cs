using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Ways;

namespace Wortoles.App.Pages.Ways;

/// <summary>One Way for the selected player: banner, level and xp, challenges, knowledge and level rewards.</summary>
public partial class WayRow : ObservableObject
{
    private readonly PlayerWaysView player;
    [ObservableProperty] private IImage? icon;
    [ObservableProperty] private bool isSelected;

    public WayRow(PlayerWay way, PlayerWaysView player)
    {
        Way = way;
        this.player = player;
        Challenges = [.. way.Challenges.OrderBy(c => c.Tier).ThenBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(c => new ChallengeRow(c, player.Changed))];
        Knowledge = [.. way.Knowledge.Select(k => new KnowledgeRow(way, k, player.Changed))];
    }

    public PlayerWay Way { get; }
    public string Name => Way.Name;
    public string? Description => Way.Description;
    public IReadOnlyList<ChallengeRow> Challenges { get; }
    public IReadOnlyList<KnowledgeRow> Knowledge { get; }

    /// <summary>Cannot go below what still pays for the learned knowledge.</summary>
    public int Level
    {
        get => Way.Level;
        set
        {
            int wanted = Math.Clamp(value, Way.MinLevel, WayRules.MaxLevel);
            if (wanted != Way.Level)
            {
                Way.Level = wanted;
                player.Changed();
            }
            else if (wanted != value)
            {
                OnPropertyChanged();
            }
        }
    }

    public int Xp
    {
        get => Way.Xp;
        set
        {
            int wanted = Math.Clamp(value, 0, XpMax);
            if (wanted != Way.Xp)
            {
                Way.Xp = wanted;
                player.Changed();
            }
            else if (wanted != value)
            {
                OnPropertyChanged();
            }
        }
    }

    public bool Completed
    {
        get => Way.Completed;
        set
        {
            if (value != Way.Completed && CanToggleCompleted)
            {
                Way.Completed = value;
                player.Changed();
            }
        }
    }

    public bool CanToggleCompleted => Way.WhyNotToggleCompleted is null;
    public string CompletedTip => Way.WhyNotToggleCompleted ?? "As if the Way's final quest were done. The quest's own rewards are not given.";
    public string LevelText => $"Level {Level}";
    public int XpMax => Way.XpMax;
    public string XpText => Way.XpToNext is { } need ? $"{Xp}/{need} XP" : $"{Xp} XP (max level)";
    public double XpPercent => Way.XpToNext is { } need ? 100.0 * Xp / need : 100;
    public string KnowledgeProgress => $"{Knowledge.Count(k => k.IsLearned)}/{Knowledge.Count} learned";
    public string PointsText => $"Way points: {Way.PointsLeft} left ({Way.Spent} learned)";
    public IReadOnlyList<RewardRow> Rewards => [.. Way.Rewards.Select(r => new RewardRow(r.Level, RewardText(r), Level >= r.Level))];

    /// <summary>Re-reads everything from the Way, its knowledge included.</summary>
    public void Refresh()
    {
        foreach (string property in new[] { nameof(Level), nameof(LevelText), nameof(Xp), nameof(XpMax), nameof(XpText), nameof(XpPercent), nameof(Rewards), nameof(PointsText), nameof(KnowledgeProgress), nameof(Completed), nameof(CanToggleCompleted), nameof(CompletedTip) })
        {
            OnPropertyChanged(property);
        }

        foreach (KnowledgeRow knowledge in Knowledge)
        {
            knowledge.Refresh();
        }
    }

    /// <summary>Sets the banner and knowledge icons; must be called on the UI thread.</summary>
    public void ApplyIcons(IItemIconProvider icons)
    {
        Icon = icons.GetIcon("way:" + Way.Id, Way.Icon);
        foreach (KnowledgeRow k in Knowledge)
        {
            k.Icon = icons.GetIcon(k.Knowledge.Id, k.Knowledge.Icon);
        }
    }

    private static string RewardText(WayReward r) => string.Join(" - ", new[] { r.Title, r.Text }.Where(t => !string.IsNullOrWhiteSpace(t)));

    [RelayCommand]
    private void Select() => player.Select(this);
}
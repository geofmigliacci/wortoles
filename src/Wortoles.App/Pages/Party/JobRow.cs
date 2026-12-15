using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>A profession of a unit: its level, and the XP of the current one.</summary>
public sealed class JobRow(UnitJob job, UnitTrait? trait, Action edited) : ObservableObject
{
    public string Name => job.Name;
    public string? Description => job.Description;
    public bool IsCurrent => trait is not null;
    public string LevelHeader { get; } = $"Level (1-{UnitJob.MaxLevel})";
    public int MaxLevel { get; } = UnitJob.MaxLevel;

    public int Level
    {
        get => job.Level;
        set
        {
            int wanted = Math.Clamp(value, 1, UnitJob.MaxLevel);
            if (wanted == job.Level)
            {
                return;
            }

            job.Level = wanted;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Description));
            edited();
        }
    }

    public int Xp
    {
        get => trait?.Xp ?? 0;
        set
        {
            int wanted = Math.Clamp(value, 0, Unit.MaxXp);
            if (trait is null || wanted == trait.Xp)
            {
                return;
            }

            trait.Xp = wanted;
            OnPropertyChanged();
            edited();
        }
    }
}
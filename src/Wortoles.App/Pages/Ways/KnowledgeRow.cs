using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.Domain.GameData;
using Wortoles.Domain.Ways;

namespace Wortoles.App.Pages.Ways;

/// <summary>A knowledge of a Way: learned or not, and when it cannot be toggled, why.</summary>
public partial class KnowledgeRow(PlayerWay way, Knowledge knowledge, Action edited) : ObservableObject
{
    [ObservableProperty] private IImage? icon;

    public Knowledge Knowledge { get; } = knowledge;
    public string Name => Knowledge.Name;
    public string? Description => Knowledge.Description;
    public bool IsLearned => way.IsLearned(Knowledge);
    public string? Why => IsLearned ? way.WhyNotForget(Knowledge) : way.WhyNotLearn(Knowledge);
    public bool IsBlocked => Why is not null;
    public bool IsLocked => !IsLearned && IsBlocked;
    public string ActionText => IsLearned ? "Forget" : "Learn";

    public void Refresh()
    {
        foreach (string property in new[] { nameof(IsLearned), nameof(Why), nameof(IsBlocked), nameof(IsLocked), nameof(ActionText) })
        {
            OnPropertyChanged(property);
        }
    }

    [RelayCommand]
    private void Toggle()
    {
        if (IsBlocked)
        {
            return;
        }

        if (IsLearned)
        {
            way.Forget(Knowledge);
        }
        else
        {
            way.Learn(Knowledge);
        }

        edited();
    }
}
using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Party;

/// <summary>One skill a unit can pick at a level.</summary>
public sealed partial class SkillTile(Skill skill, Action<SkillTile> toggle) : ObservableObject
{
    [ObservableProperty] private IImage? icon;
    [ObservableProperty] private bool isSelected;
    [ObservableProperty] private bool isLocked;

    public Skill Skill { get; } = skill;
    public string Name => Skill.Name;
    public string? Description => GameText.PlainText(Skill.Description);

    /// <summary>What unlocks a Cavalier skill in the game; null for the others.</summary>
    public string? Objective { get; init; }

    [RelayCommand]
    private void Toggle() => toggle(this);
}
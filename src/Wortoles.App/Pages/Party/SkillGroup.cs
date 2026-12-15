using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Pages.Party;

/// <summary>The skills offered at one level of the class (the first group, level 0, may hold several picks); <c>title</c> replaces the level text for a group that is not a level (a Cavalier row).</summary>
public sealed partial class SkillGroup(int level, IReadOnlyList<SkillTile> tiles, string? title = null) : ObservableObject
{
    [ObservableProperty] private bool isLocked;

    public int Level { get; } = level;
    public string Title => title ?? (Level == 0 ? "Starting skills" : $"Level {Level}");
    public IReadOnlyList<SkillTile> Tiles { get; } = tiles;
}
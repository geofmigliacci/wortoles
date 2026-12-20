using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Pages.Party;

/// <summary>A tab of the fighter's sheet. It is hidden, not removed, for a fighter without it: the bar loses its selection when its tabs change.</summary>
public sealed partial class SheetTab(string title) : ObservableObject
{
    [ObservableProperty] private bool isShown = true;
    [ObservableProperty] private bool isSelected;

    public string Title { get; } = title;
}
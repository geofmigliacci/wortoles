using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Wortoles.App.Pages.Party;

/// <summary>One of the colours on the Appearance tab.</summary>
public sealed partial class ColorTile(int color, string name, Action<int> choose) : ObservableObject
{
    [ObservableProperty] private bool isSelected;

    public int Color { get; } = color;
    public string Name { get; } = name;
    public IBrush Brush { get; } = new SolidColorBrush(unchecked((uint)color)).ToImmutable();

    [RelayCommand]
    private void Choose() => choose(Color);
}
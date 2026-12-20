using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Wortoles.App.Pages.Party;

/// <summary>A form, an injection or a mutation on the Lycanthropy tab; a null <paramref name="id"/> is a fighter that is not infected.</summary>
public sealed partial class LycanthropyTile(string? id, string name, string? description, IImage? icon, Action<LycanthropyTile> choose) : ObservableObject
{
    [ObservableProperty] private bool isSelected;

    public string? Id { get; } = id;
    public string Name { get; } = name;
    public string? Description { get; } = description;
    public IImage? Icon { get; } = icon;

    [RelayCommand]
    private void Choose() => choose(this);
}
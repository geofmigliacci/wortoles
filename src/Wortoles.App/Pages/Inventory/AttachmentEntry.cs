using System.Windows.Input;

using Avalonia.Media;

using CommunityToolkit.Mvvm.Input;

namespace Wortoles.App.Pages.Inventory;

/// <summary>An oil on a weapon or a reinforcement on an armor, with the command that takes it off.</summary>
public sealed class AttachmentEntry(string kind, string name, string? effect, IImage? icon, Action remove)
{
    public string Kind { get; } = kind;
    public string Name { get; } = name;

    /// <summary>What it does; null when the game gives it no effect.</summary>
    public string? Effect { get; } = effect;
    public IImage? Icon { get; } = icon;
    public ICommand Command { get; } = new RelayCommand(remove);
}
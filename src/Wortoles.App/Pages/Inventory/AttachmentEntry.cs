using System.Windows.Input;

using Avalonia.Media;

using CommunityToolkit.Mvvm.Input;

namespace Wortoles.App.Pages.Inventory;

/// <summary>An oil on a weapon or a reinforcement on an armor, with the command of its place: take it off, or put it on.</summary>
public sealed class AttachmentEntry(string kind, string name, IImage? icon, Action run)
{
    public string Kind { get; } = kind;
    public string Name { get; } = name;
    public IImage? Icon { get; } = icon;
    public ICommand Command { get; } = new RelayCommand(run);
}
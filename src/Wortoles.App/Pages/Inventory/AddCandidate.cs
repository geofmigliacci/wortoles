using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>An entry of the add-item, oil and reinforcement dialogs.</summary>
/// <param name="line">What is said under its name; null for nothing.</param>
/// <param name="searched">What the search looks in besides the name.</param>
/// <param name="tip">Its tooltip; null for none.</param>
public partial class AddCandidate(Item item, string? line, string? searched, string? tip) : ObservableObject
{
    [ObservableProperty] private IImage? icon;
    [ObservableProperty] private IImage? rarityBackground;

    public Item Item { get; } = item;
    public string Name => Item.Name;
    public string Kind => Item.Kind;
    public string? Line { get; } = line;
    public string? Tip { get; } = tip;

    public bool Matches(string text) =>
        Name.Contains(text, StringComparison.CurrentCultureIgnoreCase) || searched?.Contains(text, StringComparison.CurrentCultureIgnoreCase) == true;
}
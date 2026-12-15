using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

public partial class AddCandidate(Item item) : ObservableObject
{
    [ObservableProperty] private IImage? icon;

    public Item Item { get; } = item;
    public string Name => Item.Name;
    public string Kind => Item.Kind;
}
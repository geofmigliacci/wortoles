using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Pages.Compendium;

/// <summary>An ingredient of a recipe: its icon, name and quantity.</summary>
public partial class IngredientRow(string item, string name, int qty) : ObservableObject
{
    [ObservableProperty] private IImage? icon;

    public string Item { get; } = item;
    public string Name { get; } = name;
    public int Qty { get; } = qty;
    public string Text => $"{Qty} {Name}";
}
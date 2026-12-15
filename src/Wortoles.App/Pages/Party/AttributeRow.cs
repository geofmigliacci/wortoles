using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Pages.Party;

/// <summary>One attribute of a unit. <c>Total</c> is the class's starting value plus the unit's bonuses; editing it changes the bonuses.</summary>
public sealed partial class AttributeRow(string key, string name, int baseValue, int total) : ObservableObject
{
    [ObservableProperty] private int total = total;

    public string Key { get; } = key;
    public string Name { get; } = name;
    public int Base { get; } = baseValue;
    public string BaseText => $"class {Base}";
}
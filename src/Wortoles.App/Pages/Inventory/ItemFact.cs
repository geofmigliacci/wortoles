namespace Wortoles.App.Pages.Inventory;

/// <summary>A number of the item card. A stat stands out from what the item needs, weighs and costs.</summary>
public sealed record ItemFact(string Value, string Name, bool IsStat);
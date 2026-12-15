namespace Wortoles.App.Pages.Inventory;

/// <summary>The Inventory page: the wallet and the chest side by side. Both stay save sections of their own; this only groups them for the view.</summary>
public sealed class InventoryViewModel(WalletViewModel wallet, ChestViewModel chest) : IPage
{
    public string Title => "Inventory";

    public WalletViewModel Wallet { get; } = wallet;

    public ChestViewModel Chest { get; } = chest;
}
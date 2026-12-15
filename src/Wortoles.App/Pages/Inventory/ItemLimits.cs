using Wortoles.Domain.Chests;
using Wortoles.Domain.Wallet;

namespace Wortoles.App.Pages.Inventory;

/// <summary>The Domain's limits on chest and wallet numbers, as the number boxes take them.</summary>
public static class ItemLimits
{
    public static double MaxCount => WalletRules.MaxCount;
    public static double MaxUsage => ChestItem.MaxUsage;
    public static double MaxQuality => ChestItem.MaxQuality;
    public static double MinLevel => ChestItem.MinLevel;
    public static double MaxLevel => ChestItem.MaxLevel;
    public static string StarsHeader => $"Stars (0-{ChestItem.MaxQuality})";
    public static string LevelHeader => $"Level ({ChestItem.MinLevel}-{ChestItem.MaxLevel})";
}
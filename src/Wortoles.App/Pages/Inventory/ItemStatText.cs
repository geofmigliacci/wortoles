using System.Globalization;
using System.Text.RegularExpressions;

using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>How an item's stats read in the item card and under the name of an oil or a reinforcement.</summary>
internal static partial class ItemStatText
{
    /// <summary>"Dexterity +170"; an attribute the game does not name shows its identifier in words.</summary>
    public static string Format(ItemStat s) => $"{Name(s)} {Value(s)}";

    public static string Name(ItemStat s) => s.Name ?? Words().Replace(s.Attribute, " ");

    public static string Value(ItemStat s) => s.Value.ToString("+0.##;-0.##;0", CultureInfo.InvariantCulture) + (s.IsPercent ? "%" : string.Empty);

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex Words();
}
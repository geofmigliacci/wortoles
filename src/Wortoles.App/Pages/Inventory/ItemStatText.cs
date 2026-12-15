using System.Globalization;
using System.Text.RegularExpressions;

using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>How an item's stats read in the item card and in the add-item dialog.</summary>
internal static partial class ItemStatText
{
    /// <summary>"MaxHealth" becomes "Max Health"; the game stores the attribute as an identifier.</summary>
    public static string Format(ItemStat s)
    {
        string attr = Words().Replace(s.Attribute, " ");
        string text = $"{attr} {s.Value.ToString("0.##", CultureInfo.InvariantCulture)}";
        return s.UpValue != 0 ? $"{text} (scales +{s.UpValue.ToString("0.##", CultureInfo.InvariantCulture)})" : text;
    }

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial Regex Words();
}
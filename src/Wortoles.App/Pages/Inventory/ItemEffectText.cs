using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

public sealed class ItemEffectText : IItemEffectText
{
    public string? Describe(Item item)
    {
        string stats = string.Join(" · ", (item.Stats ?? []).Select(ItemStatText.Format));
        string? skill = GameText.PlainText(item.Skill?.Description);
        string text = string.Join('\n', new[] { stats, skill }.Where(t => !string.IsNullOrEmpty(t)));
        return text.Length > 0 ? text : null;
    }
}
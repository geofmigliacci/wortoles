using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Inventory;

/// <summary>Says in words what an oil or a reinforcement does, for the lines under their names and the search of their dialogs.</summary>
public interface IItemEffectText
{
    /// <summary>"Dexterity +4 · Critical Hit +6%", then what its skill does on the next line; null when it does nothing.</summary>
    string? Describe(Item item);
}
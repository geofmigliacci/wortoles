namespace Wortoles.Domain.Chests;

/// <summary>What the game treats an item as: it decides which of its values can be edited.</summary>
public enum ItemCategory
{
    Plain,
    Weapon,
    Armor,
    Helmet,

    /// <summary>Has stars and a level like gear, but is not one the editor creates.</summary>
    Quality,
    Consumable,
    Other,
}
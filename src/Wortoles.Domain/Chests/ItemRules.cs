using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Chests;

/// <summary>Which items the editor may create, and what each one is.</summary>
public static class ItemRules
{
    // The item types the game itself stores in the party chest, by what it creates them as (st.$Item.create, which follows a type's parents).
    // Wand and MageBook come from the QoLLU mod: a kind of Weapon and of LeftHand.
    private static readonly HashSet<string> WeaponTypes =
    [
        "Axe", "Axe2H", "Bow", "Censer", "Crossbow", "Dagger", "FistWeapon", "Lance", "Mace", "Mace2H", "Polearm", "Sword", "Sword2H", "Wand",
    ];

    private static readonly HashSet<string> ArmorTypes =
    [
        "Armor", "ArmorHeavy", "ArmorLight", "ArmorMedium", "HeavyWarHorseArmor", "HorseArmor", "LightWarHorseArmor", "MediumWarHorseArmor", "Shield",
    ];

    private static readonly HashSet<string> HelmetTypes = ["Helmet", "HelmetHeavy", "HelmetLight", "HelmetMedium"];

    /// <summary>Everything without a quality or a level.</summary>
    private static readonly HashSet<string> PlainTypes =
    [
        "A2Fuel", "Alcohol", "ArmorLayer", "BackPackAccessory", "BeltAccessory", "BigAntiquity", "Codex", "CollarAccessory", "Component", "Consumable",
        "CookedFish", "CookedMeal", "CookedMeat", "Dessert", "DriedFish", "DriedMeat", "Feast", "Fish", "Flowers", "Food", "FreshwaterFish", "Fruits",
        "Injection", "LeftHand", "Luxuries", "MageBook", "Map", "Meat", "Miscellaneous", "Oil", "Other", "Plants", "Recipe", "Remedy", "SaddleAccessory", "SeaFish", "SkillManual",
        "SmallAntiquity", "Specialty", "Tisane", "TrackMap", "TradeGoods", "Trinket", "Vegetables",
    ];

    /// <summary>Gear an item can be created as; <see cref="ChestItem.IsGear"/> is wider because it also reads existing items of the quality-only kind.</summary>
    public static bool IsGear(ItemCategory category) => category is ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Helmet;

    /// <summary>What to create <paramref name="def"/> as, or null with a human reason when it must not be added.</summary>
    public static ItemCategory? CategoryFor(Item def, out string? refusal)
    {
        refusal = null;
        if (def.Kind == "HideoutMap")
        {
            refusal = "The game creates this item with its own class; adding it plainly crashes the game.";
        }
        else if (def.Icon is null)
        {
            refusal = "This is a placeholder without an icon; the game crashes on it.";
        }
        else if (CategoryOf(def.Type) is not { } category)
        {
            refusal = $"The game does not store items of type {def.Type ?? "?"} in the party chest.";
        }
        else
        {
            return category;
        }

        return null;
    }

    private static ItemCategory? CategoryOf(string? type)
    {
        if (type is null)
        {
            return null;
        }

        if (WeaponTypes.Contains(type))
        {
            return ItemCategory.Weapon;
        }

        if (ArmorTypes.Contains(type))
        {
            return ItemCategory.Armor;
        }

        if (HelmetTypes.Contains(type))
        {
            return ItemCategory.Helmet;
        }

        if (PlainTypes.Contains(type))
        {
            return ItemCategory.Plain;
        }

        return null;
    }
}
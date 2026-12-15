using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Chests;

/// <summary>Which items the editor may create, and what each one is.</summary>
public static class ItemRules
{
    /// <summary>Item types the game itself stores in the party chest, and as what (as <c>st.$Item.create</c> does).</summary>
    private static readonly Dictionary<string, ItemCategory> TypeCategory = Build();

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
        else if (def.Type is null || !TypeCategory.TryGetValue(def.Type, out ItemCategory category))
        {
            refusal = $"The game does not store items of type {def.Type ?? "?"} in the party chest.";
        }
        else
        {
            return category;
        }

        return null;
    }

    private static Dictionary<string, ItemCategory> Build()
    {
        Dictionary<string, ItemCategory> m = new(StringComparer.Ordinal);
        foreach (string t in "Axe Axe2H Bow Censer Crossbow Dagger FistWeapon Mace Mace2H Polearm Sword Sword2H".Split(' '))
        {
            m[t] = ItemCategory.Weapon;
        }

        foreach (string t in "Armor ArmorHeavy ArmorLight ArmorMedium Shield".Split(' '))
        {
            m[t] = ItemCategory.Armor;
        }

        foreach (string t in "Helmet HelmetHeavy HelmetLight HelmetMedium".Split(' '))
        {
            m[t] = ItemCategory.Helmet;
        }

        foreach (string t in ("A2Fuel Alcohol AnimalAccessory ArmorLayer BackPackAccessory BeltAccessory BigAntiquity Codex Component "
            + "Consumable CookedFish CookedMeal CookedMeat Dessert DriedFish DriedMeat Feast Fish Flowers Food FreshwaterFish Fruits "
            + "Injection LeftHand Luxuries Map Meat Miscellaneous Oil Other Plants Recipe Remedy SeaFish SkillManual SmallAntiquity "
            + "Specialty Tisane TrackMap TradeGoods Trinket Vegetables").Split(' '))
        {
            m[t] = ItemCategory.Plain;
        }

        return m;
    }
}
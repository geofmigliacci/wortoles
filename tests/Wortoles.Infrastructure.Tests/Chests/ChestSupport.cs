using Wortoles.Domain.GameData;

namespace Wortoles.Infrastructure.Tests.Chests;

/// <summary>The items the chest tests share.</summary>
internal static class ChestSupport
{
    public static readonly IconRef Icon = new("ui/x.png", 0, 0, 64, 64);
    public static readonly Item Bread = new("Bread", "Bread", "Food", Icon, 1, 1);
    public static readonly Item Armor = new("TestArmor", "Armor", "ArmorMedium", Icon, 1, 2);
}
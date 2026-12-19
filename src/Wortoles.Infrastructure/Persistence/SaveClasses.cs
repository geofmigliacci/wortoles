
namespace Wortoles.Infrastructure.Persistence;

/// <summary>Class names the game writes into a save; the one place they are spelled out.</summary>
public static class SaveClasses
{
    public const string Unit = "st.Unit";
    public const string UnitTrait = "st.UnitTrait";
    public const string UnitClassesData = "st.unit.UnitClassesData";
    public const string LycanthropeData = "st.unit.UnitClassDataWerewolf";
    public const string Status = "st.Status";
    public const string GameState = "st.GameState";
    public const string Player = "ent.Player";

    public const string Inventory = "st.Inventory";
    public const string PlainItem = "st.Item";
    public const string Weapon = "st.item.Weapon";
    public const string Armor = "st.item.Armor";
    public const string Helmet = "st.item.Helmet";
    public const string Quality = "st.item.Quality";
    public const string Consumable = "st.item.Consumable";
}
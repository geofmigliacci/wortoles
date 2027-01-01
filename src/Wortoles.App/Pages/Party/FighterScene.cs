using Wortoles.App.Services;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>Chooses the picture behind a fighter's name. The game has none per class: these are the closest of its landscapes.</summary>
public static class FighterScene
{
    private static readonly Dictionary<string, Scene> ByWeaponClass = new(StringComparer.Ordinal)
    {
        ["Swordman"] = Scene.Cliff,
        ["Bowman"] = Scene.WalledTown,
        ["Rogue"] = Scene.Hood,
        ["Spearman"] = Scene.Bay,
        ["Axeman"] = Scene.Swamp,
        ["Brute"] = Scene.Mace,
        ["Pugilist"] = Scene.Mountain,
        ["Arbalist"] = Scene.BurningFields,
        ["Thaumaturge"] = Scene.Cave,
    };

    private static readonly HashSet<string> PolarAnimals = new(StringComparer.Ordinal) { "SnowWolf", "SnowAlpha", "WhiteBear" };

    public static Scene Of(Unit unit)
    {
        if (unit.Lycanthropy.Form is not null)
        {
            return Scene.Night;
        }

        if (unit.Cavalier is not null)
        {
            return Scene.Ride;
        }

        if (unit.Skills is { } tree && ByWeaponClass.TryGetValue(tree.Weapon.Id, out Scene scene)) // a specialization has the picture of its weapon class
        {
            return scene;
        }

        if (unit.IsMount || unit.Kind == "Pony")
        {
            return Scene.Farm;
        }

        return PolarAnimals.Contains(unit.Kind ?? string.Empty) ? Scene.SnowyCastle : Scene.Countryside;
    }
}
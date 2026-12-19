using Avalonia.Media;

using Wortoles.Domain;
using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Party;

/// <summary>A class or animal in the "Add fighter" list.</summary>
public sealed class FighterChoice(UnitClass unitClass, GameCatalog catalog, IImage? icon)
{
    public UnitClass Class { get; } = unitClass;
    public IImage? Icon { get; } = icon;
    public string Name => Class.Name;

    public string Group { get; } = unitClass.IsWeaponClass ? "Class"
        : unitClass.IsMount ? "War horse"
        : catalog.WeaponClassOf(unitClass) is { } weapon ? $"{weapon.Name} specialization"
        : "Animal";

    public string Description { get; } =
        "Skills: " + string.Join(", ", unitClass.Skills.Where(s => s.MinLevel is null or 0).Select(s => catalog.FindSkill(s.Skill)?.Name ?? s.Skill)) + "."
        + (unitClass.Content is { } content ? $" Comes with the game's {content} content: only add it if your game has it." : string.Empty);
}
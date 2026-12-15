using Avalonia.Media;

using Wortoles.Domain.GameData;

namespace Wortoles.App.Pages.Party;

/// <summary>A specialization of the unit's weapon class.</summary>
public sealed class SpecTile(UnitClass unitClass, Skill? classSkill)
{
    public IImage? Icon { get; set; }
    public bool IsCurrent { get; set; }
    public UnitClass Class { get; } = unitClass;
    public string Name => Class.Name;
    public string? Description => Skill is null ? null : Skill.Name + ": " + GameText.PlainText(Skill.Description);
    public Skill? Skill { get; } = classSkill;
}
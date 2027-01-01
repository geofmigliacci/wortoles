using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>Makes the units added in the editor.</summary>
internal static class UnitFactory
{
    /// <summary>The wage the game's own starting fighters are hired at.</summary>
    private const int StartingSalary = 14;

    private const UnitField AllFields = UnitField.Level | UnitField.Xp | UnitField.AptitudePoints | UnitField.Upgrades | UnitField.LearntSkills
        | UnitField.SkillLevels | UnitField.Class | UnitField.UsedUpgrades | UnitField.Traits | UnitField.Salary | UnitField.Name;

    /// <summary>A new party member, as <see cref="Campaign.AddFighter"/> describes.</summary>
    public static Unit Create(Campaign campaign, UnitClass unitClass, string name, bool woman, string? traitRefusal)
    {
        UnitClass start = campaign.Catalog.WeaponClassOf(unitClass) ?? unitClass; // a specialization is picked on its weapon class
        Unit unit = new(campaign, campaign.NewUid())
        {
            Name = name,
            InParty = true,
            Stored = unitClass.WeaponType is not null && campaign.KeepsLycanthropy ? AllFields | UnitField.Lycanthropy : AllFields,
            TraitRefusal = traitRefusal,
            Recruit = new Recruit(woman, unitClass.IsMount, start.IsWeaponClass ? start.Gear : null, [.. Enumerable.Range(0, Recruit.UidCount).Select(_ => campaign.NewUid())]),
        };
        unit.Load(start.Id, 1, 0, 0, 0, [], [], new Dictionary<string, int>(), [], StartingSalary);
        unit.Traits.LoadJobs(null, []);
        if (unitClass.WeaponType is not null)
        {
            Look[] looks = [.. campaign.Units.Where(u => u.Look?.Woman == woman && (u.ClassId == "Civil" || u.UnitClass?.WeaponType is not null)).Select(u => u.Look!)];
            unit.LoadLook(looks.Length == 0 ? null : looks[unit.Uid % looks.Length]);
        }

        if (unitClass.Id == "Pony")
        {
            unit.LoadHorseLook(new HorseLook(true, 1));
        }
        else if (unitClass.IsMount)
        {
            unit.LoadHorseLook(campaign.Units.Select(u => u.HorseLook).FirstOrDefault(l => l is { IsPony: false }));
        }

        unit.Skills = SkillTree.Create(unit, campaign.Catalog);
        if (unit.Skills?.Tiers.FirstOrDefault(t => t.Level == 0) is { Skills: [Skill first, ..] })
        {
            unit.Skills.Toggle(first.Id);
        }

        if (unitClass.Id != start.Id)
        {
            unit.Skills?.Specialize(unitClass.Id);
        }

        if (unitClass.InnateTrait is { } trait && traitRefusal is null && campaign.Catalog.FindTrait(trait) is not null)
        {
            _ = unit.Traits.Add(trait);
        }

        return unit;
    }
}
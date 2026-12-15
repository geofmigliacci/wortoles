using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>Rules for editing a unit, kept out of the view models so they can be tested alone.</summary>
public static class UnitRules
{
    /// <summary>The game's <c>SalaryCoefPerLevel</c>, by management difficulty.</summary>
    private static readonly int[] SalaryCoefPerLevel = [4, 4, 3, 2];

    /// <summary>
    /// Returns the bonuses changed so the attribute adds up to <paramref name="total"/>: the last plain bonus of that attribute
    /// takes the difference (a new one is added when there is none).
    /// </summary>
    public static List<UnitUpgrade> WithTotal(IReadOnlyList<UnitUpgrade> current, string attribute, int baseValue, int total)
    {
        List<UnitUpgrade> result = [.. current];
        int delta = total - baseValue - result.Where(u => u.Attribute == attribute).Sum(u => u.Value);
        if (delta == 0)
        {
            return result;
        }

        int at = result.FindLastIndex(u => u.Attribute == attribute && !u.Base);
        if (at < 0)
        {
            result.Add(new UnitUpgrade(attribute, false, delta));
        }
        else if (result[at].Value + delta == 0)
        {
            result.RemoveAt(at);
        }
        else
        {
            result[at] = result[at] with { Value = result[at].Value + delta };
        }

        return result;
    }

    /// <summary>Why <paramref name="trait"/> cannot be added to a unit that has <paramref name="current"/>, or null when it can.</summary>
    public static string? TraitProblem(Trait trait, IReadOnlyCollection<string> current, Func<string, Trait?> find) =>
        current.Contains(trait.Id) ? $"{trait.Name} is already there."
        : current.Any(k => trait.CantBeWith.Contains(k) || find(k)?.CantBeWith.Contains(trait.Id) == true) ? $"{trait.Name} cannot go with the unit's other traits."
        : null;

    /// <summary>
    /// The wage the game shows and pays: the hiring wage plus the game's <c>SalaryCoefPerLevel</c> for each level above 1,
    /// less <paramref name="percentOff"/> (the Volunteer trait), rounded up. A hiring wage of 0 means unpaid: the game then shows no wage at all.
    /// ponytail: checked in game on two fighters (2 at level 15 gives 58; 1 at level 15 with Volunteer gives 52), easiest difficulty only;
    /// the game's difficulty factor did not show there, and skills that change the wage (Artisan) are left out.
    /// </summary>
    public static int PaidSalary(int baseSalary, int level, int difficulty, int percentOff = 0) => baseSalary == 0 ? 0 :
        (int)Math.Ceiling((baseSalary + SalaryCoefPerLevel[Math.Clamp(difficulty, 0, SalaryCoefPerLevel.Length - 1)] * (Math.Max(level, 1) - 1)) * (100 - percentOff) / 100.0);
}
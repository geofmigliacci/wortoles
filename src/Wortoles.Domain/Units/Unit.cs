using Wortoles.Domain.GameData;

namespace Wortoles.Domain.Units;

/// <summary>A character or animal of the save.</summary>
public sealed class Unit
{
    /// <summary>The highest level (the game's <c>MaxLevelLock</c>). The save stores the level the game shows: a new character is level 1.</summary>
    public const int MaxLevel = 15;

    public const int MaxAptitudePoints = 999;
    public const int MaxXp = 1_000_000;
    public const int MaxSalary = 9_999;

    /// <summary>The largest attribute bonus, either way.</summary>
    public const int MaxBonus = 999;

    private readonly Campaign campaign;
    private int level;
    private int aptitudePoints;
    private int salary;
    private int xp;
    private SkillTree? skills;
    private Cavalier? cavalier;
    private Look? look;
    private HorseLook? horseLook;

    internal Unit(Campaign campaign, int uid)
    {
        this.campaign = campaign;
        Uid = uid;
        Traits = new UnitTraits(this, campaign);
        Lycanthropy = new Lycanthropy(this, campaign);
        Improvements = new SkillImprovements(this, campaign.Catalog);
    }

    public int Uid { get; }
    public string? Name { get; internal set; }

    /// <summary>The unit's class id; a specialization is one too (<c>ArbalistSpe01</c>).</summary>
    public string? Kind { get; private set; }

    /// <summary>The class that overrides <see cref="Kind"/>, when the save names one.</summary>
    public string? Class { get; internal init; }

    public bool InParty { get; internal init; }

    /// <summary>The horse the unit rides; null for a unit on foot.</summary>
    internal int? MountUid { get; init; }

    /// <summary>The values the save keeps for this unit.</summary>
    public UnitField Stored { get; internal init; }

    /// <summary><see cref="Class"/>, or else <see cref="Kind"/>.</summary>
    public string ClassId => string.IsNullOrEmpty(Class) ? Kind ?? string.Empty : Class;

    /// <summary>The class as the game names it (Scorpion), or its id when the game data does not know it.</summary>
    public string ClassName => UnitClass?.Name ?? ClassId;

    /// <summary>The picture that stands for the class: its first skill's; null when the class is unknown or has no skill.</summary>
    public IconRef? ClassIcon => UnitClass is { } unitClass ? campaign.Catalog.FirstSkill(unitClass)?.Icon : null;

    /// <summary>A horse a fighter can ride.</summary>
    public bool IsMount => UnitClass?.IsMount == true;

    /// <summary>Starting attribute values of the unit's class; null when the class is unknown.</summary>
    public IReadOnlyDictionary<string, int>? BaseAttributes => campaign.Catalog.FindClass(ClassId)?.BaseAttributes;

    /// <summary>Xp needed to leave the current level; null at the last level.</summary>
    public int? XpToNext => Level >= 1 && Level < campaign.Catalog.LevelXp.Count ? (campaign.Catalog.LevelXp[Level] + 19) / 20 * 20 : null;

    public int Level
    {
        get => level;
        set => level = value < 1 ? throw new ArgumentOutOfRangeException(nameof(value), $"level must be 1..{MaxLevel}.") : Checked(UnitField.Level, value, MaxLevel, "level");
    }

    public int AptitudePoints
    {
        get => aptitudePoints;
        set => aptitudePoints = Checked(UnitField.AptitudePoints, value, MaxAptitudePoints, "aptitudePoints");
    }

    public int Xp
    {
        get => xp;
        set => xp = Checked(UnitField.Xp, value, MaxXp, "xp");
    }

    /// <summary>The wage the unit was hired at (<c>baseSalary</c>); the game adds to it per level and difficulty.</summary>
    public int Salary
    {
        get => salary;
        set => salary = Checked(UnitField.Salary, value, MaxSalary, "baseSalary");
    }

    /// <summary>The wage the game shows for the unit: <see cref="Salary"/> plus a raise per level, less what the Volunteer trait takes off.</summary>
    public int PaidSalary => UnitRules.PaidSalary(salary, level, campaign.SimDifficulty,
        (int)Traits.Where(t => t.Kind == "Volunteer").Sum(t => t.Trait?.Vars?.GetValueOrDefault("value") ?? 0));

    /// <summary>The upgrade points spent on skill picks and the specialization; 0 when the save does not keep them.</summary>
    public int UsedUpgrades { get; private set; }

    /// <summary>Attribute bonuses: an attribute's total is the class value plus its bonuses.</summary>
    public IReadOnlyList<UnitUpgrade> Upgrades { get; private set; } = [];

    /// <summary>The unit's traits and professions.</summary>
    public UnitTraits Traits { get; }

    /// <summary>What the unit turns into, when it is a lycanthrope.</summary>
    public Lycanthropy Lycanthropy { get; }

    public IReadOnlyList<string> LearntSkills { get; private set; } = [];

    /// <summary>The unit's face, hair and colours; null when they cannot be edited (an animal, a character with a face of its own, a save from 2023).</summary>
    public Look? Look
    {
        get => look;
        set
        {
            if (value is not { IsValid: true })
            {
                throw new ArgumentException("The game has no such look.", nameof(value));
            }

            look = look is null ? throw new NotSupportedException("This unit's look cannot be edited.") : value;
        }
    }

    /// <summary>The coat of a war horse or a pony; null for any other unit, or when it cannot be edited.</summary>
    public HorseLook? HorseLook
    {
        get => horseLook;
        set
        {
            if (value is not { IsValid: true })
            {
                throw new ArgumentException("The game has no such coat.", nameof(value));
            }

            horseLook = horseLook?.IsPony == value.IsPony ? value : throw new NotSupportedException("This unit cannot have that coat.");
        }
    }

    /// <summary>Improved skills: skill id to level, 2 for the improved version.</summary>
    public IReadOnlyDictionary<string, int> SkillLevels { get; private set; } = new Dictionary<string, int>();

    /// <summary>The skill picks of the unit's class; null when the class has none (animals, special units).</summary>
    public SkillTree? Skills
    {
        get => skills;
        internal set
        {
            skills = value;
            Improvements.Track();
        }
    }

    /// <summary>The unit's Cavalier progress; null when it is not a rider.</summary>
    public Cavalier? Cavalier
    {
        get => cavalier;
        internal set
        {
            cavalier = value;
            if (value is not null)
            {
                value.Changed = Improvements.Sync;
            }

            Improvements.Track();
        }
    }

    /// <summary>The improved versions of the unit's skills.</summary>
    public SkillImprovements Improvements { get; }

    internal UnitClass? UnitClass => Kind is null ? null : campaign.Catalog.FindClass(Kind);

    /// <summary>Why no trait can be added to any unit of this save; null when one can.</summary>
    internal string? TraitRefusal { get; init; }

    /// <summary>Set for a unit that was added in the editor; null for one read from the save.</summary>
    internal Recruit? Recruit { get; init; }

    /// <summary>Gives the unit another name, one the game would take (<see cref="UnitRules.NameProblem"/>).</summary>
    public void Rename(string name)
    {
        if (UnitRules.NameProblem(name) is { } problem)
        {
            throw new ArgumentException(problem, nameof(name));
        }

        if (!Stored.HasFlag(UnitField.Name))
        {
            throw new NotSupportedException("Wartales does not let this unit be renamed.");
        }

        Name = name;
    }

    public void SetUpgrades(IReadOnlyList<UnitUpgrade> upgrades)
    {
        if (upgrades.Any(u => string.IsNullOrWhiteSpace(u.Attribute) || u.Value is < -MaxBonus or > MaxBonus))
        {
            throw new ArgumentOutOfRangeException(nameof(upgrades), $"Each bonus needs an attribute and a value of -{MaxBonus}..{MaxBonus}.");
        }

        Require(UnitField.Upgrades, "upgrades");
        Upgrades = [.. upgrades];
    }

    /// <summary>Improves skills (or takes the improvement back).</summary>
    public void SetSkillLevels(IReadOnlyDictionary<string, int> levels)
    {
        if (levels.Keys.Any(string.IsNullOrWhiteSpace) || levels.Values.Any(l => l is < 2 or > 9) || levels.Count > 64)
        {
            throw new ArgumentException("Each improved skill needs an id and a level of 2..9 (at most 64 skills).", nameof(levels));
        }

        Require(UnitField.SkillLevels, "skillLevels");
        SkillLevels = new Dictionary<string, int>(levels);
    }

    /// <summary>
    /// Replaces the learned skills and, when given, the class and the count of spent upgrade points (each pick at level 2 and above, and the
    /// specialization), which the game uses to tell whether the specialization was chosen. <see cref="Skills"/> applies the game's picking rules.
    /// </summary>
    internal void SetSkills(IReadOnlyList<string> learnt, string? kind = null, int? usedUpgrades = null)
    {
        if (learnt.Any(string.IsNullOrWhiteSpace) || learnt.Distinct().Count() != learnt.Count || learnt.Count > 64 || kind is { Length: 0 })
        {
            throw new ArgumentException("Skills must be distinct, non-empty ids (at most 64).", nameof(learnt));
        }

        Require(UnitField.LearntSkills, "learntSkills");
        if (kind is not null && kind != Kind && !Stored.HasFlag(UnitField.Class))
        {
            throw new NotSupportedException("This save does not store the unit's class where it can be edited.");
        }

        if (usedUpgrades is < 0 or > 99)
        {
            throw new ArgumentOutOfRangeException(nameof(usedUpgrades), "usedUpgrades must be 0..99.");
        }

        LearntSkills = [.. learnt];
        Kind = kind ?? Kind;
        if (usedUpgrades is { } used && Stored.HasFlag(UnitField.UsedUpgrades))
        {
            UsedUpgrades = used;
        }
    }

    /// <summary>Called by the mapper, for a look that can be edited.</summary>
    internal void LoadLook(Look? saved) => look = saved;

    /// <summary>Called by the mapper, for a coat that can be edited.</summary>
    internal void LoadHorseLook(HorseLook? saved) => horseLook = saved;

    internal void Load(string? kind, int level, int aptitudePoints, int xp, int usedUpgrades, IReadOnlyList<UnitUpgrade> upgrades,
        IReadOnlyList<string> learnt, IReadOnlyDictionary<string, int> skillLevels, IEnumerable<UnitTrait> saved, int salary = 0)
    {
        Kind = kind;
        this.level = level;
        this.aptitudePoints = aptitudePoints;
        this.xp = xp;
        this.salary = salary;
        UsedUpgrades = usedUpgrades;
        Upgrades = upgrades;
        LearntSkills = learnt;
        SkillLevels = skillLevels;
        Improvements.Load(skillLevels);
        Traits.Load(saved);
    }

    /// <summary>Throws when the save does not keep <paramref name="field"/> for this unit.</summary>
    internal void Require(UnitField field, string name)
    {
        if (!Stored.HasFlag(field))
        {
            throw new NotSupportedException($"This save does not store '{name}' for this unit, so it cannot be edited.");
        }
    }

    private int Checked(UnitField field, int value, int max, string name)
    {
        if (value < 0 || value > max)
        {
            throw new ArgumentOutOfRangeException(name, $"{name} must be 0..{max}");
        }

        Require(field, name);
        return value;
    }
}
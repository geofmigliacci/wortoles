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

    /// <summary>The trait every lycanthrope has, whatever its form.</summary>
    private const string LycanthropeTrait = "Werewolf";

    /// <summary>The wage the game's own starting fighters are hired at.</summary>
    private const int StartingSalary = 14;

    private const UnitField AllFields = UnitField.Level | UnitField.Xp | UnitField.AptitudePoints | UnitField.Upgrades | UnitField.LearntSkills
        | UnitField.SkillLevels | UnitField.Class | UnitField.UsedUpgrades | UnitField.Traits | UnitField.Salary | UnitField.Name;

    private readonly Campaign campaign;
    private readonly List<UnitTrait> traits = [];
    private readonly List<UnitJob> jobs = [];
    private bool jobsStored;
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
        (int)traits.Where(t => t.Kind == "Volunteer").Sum(t => t.Trait?.Vars?.GetValueOrDefault("value") ?? 0));

    /// <summary>The upgrade points spent on skill picks and the specialization; 0 when the save does not keep them.</summary>
    public int UsedUpgrades { get; private set; }

    /// <summary>Attribute bonuses: an attribute's total is the class value plus its bonuses.</summary>
    public IReadOnlyList<UnitUpgrade> Upgrades { get; private set; } = [];

    public IReadOnlyList<UnitTrait> Traits => traits;

    /// <summary>The unit's current profession, one of its <see cref="Traits"/>; null without one.</summary>
    public UnitTrait? Job { get; private set; }

    /// <summary>Whether the save keeps the unit's professions, so that one can be given (<see cref="SetJob"/>).</summary>
    public bool CanHaveJobs => jobsStored;

    /// <summary>Every profession the unit has practised, the current one included; empty when the save does not keep them.</summary>
    public IReadOnlyList<UnitJob> Jobs => jobs;

    /// <summary>The class id of what the unit turns into, one of <see cref="LycanthropeForms"/>; null when it is no lycanthrope.</summary>
    public string? LycanthropeForm { get; private set; }

    /// <summary>What the unit can be made to turn into; empty when it cannot be a lycanthrope (an animal, someone outside the party).</summary>
    public IReadOnlyList<UnitClass> LycanthropeForms => Stored.HasFlag(UnitField.Lycanthropy) ? campaign.Catalog.LycanthropeForms : [];

    /// <summary>The skill id of the injection a lycanthrope got, one of <see cref="LycanthropeInjections"/>; null for none.</summary>
    public string? LycanthropeInjection { get; private set; }

    /// <summary>What the unit can be injected with once it is a lycanthrope; empty when it cannot be one.</summary>
    public IReadOnlyList<Item> LycanthropeInjections => LycanthropeForms.Count == 0 ? [] : campaign.Catalog.LycanthropeInjections;

    /// <summary>The mutations a lycanthrope of this form can get; empty when the unit is none. The unit has those whose skill is in <see cref="LearntSkills"/>.</summary>
    public IReadOnlyList<Item> LycanthropeMutations => LycanthropeForm is { } form ? [.. campaign.Catalog.LycanthropeMutations.Where(m => m.ForClasses.Count == 0 || m.ForClasses.Contains(form))] : [];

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

    /// <summary>The uids of the two objects that make a unit a lycanthrope, for a save that does not have them yet.</summary>
    internal (int Status, int Form) LycanthropeUids { get; private set; }

    /// <summary>The uid of the injection, for a save that does not have one on this unit yet.</summary>
    internal int InjectionUid { get; private set; }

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

    public UnitTrait AddTrait(string kind, int level = 0, int xp = 0)
    {
        if (string.IsNullOrWhiteSpace(kind) || level is < 0 or > 20 || xp is < 0 or > 1_000_000 || traits.Any(t => t.Kind == kind))
        {
            throw new ArgumentException("Traits must be unique, with a level of 0..20.", nameof(kind));
        }

        Require(UnitField.Traits, "traits");
        Trait? def = campaign.Catalog.FindTrait(kind);
        if (def is not null && WhyNotAddTrait(def) is { } why)
        {
            throw new NotSupportedException(why);
        }

        if (TraitRefusal is not null)
        {
            throw new NotSupportedException(TraitRefusal);
        }

        UnitTrait trait = new(campaign.NewUid(), kind, level, xp, def);
        traits.Add(trait);
        return trait;
    }

    public void RemoveTrait(UnitTrait trait)
    {
        if (trait.IsPinned)
        {
            throw new NotSupportedException("This trait holds the only copy of data the rest of the save uses (a relationship holds the other character), so it cannot be removed.");
        }

        if (!traits.Remove(trait))
        {
            throw new ArgumentException("The trait does not belong to the unit.", nameof(trait));
        }

        if (trait == Job)
        {
            Job = null;
        }

        if (trait.Kind == LycanthropeTrait)
        {
            Cure();
        }
    }

    /// <summary>Makes the unit a lycanthrope that turns into <paramref name="form"/>, or cures it (null). The trait comes and goes with it, and the cure takes the injection and the mutations away as in the game.</summary>
    public void SetLycanthropeForm(string? form)
    {
        if (form == LycanthropeForm)
        {
            return;
        }

        Require(UnitField.Lycanthropy, "lycanthropy");
        UnitTrait? trait = traits.FirstOrDefault(t => t.Kind == LycanthropeTrait);
        if (form is null)
        {
            if (trait is not null)
            {
                RemoveTrait(trait);
            }

            Cure();
            return;
        }

        if (LycanthropeForms.All(f => f.Id != form))
        {
            throw new ArgumentException($"{form} is not a form of lycanthropy.", nameof(form));
        }

        if (trait is null)
        {
            Require(UnitField.Traits, "traits");
            if (TraitRefusal is not null)
            {
                throw new NotSupportedException(TraitRefusal);
            }

            traits.Add(new UnitTrait(campaign.NewUid(), LycanthropeTrait, 0, 0, campaign.Catalog.FindTrait(LycanthropeTrait)));
        }

        LycanthropeUids = (campaign.NewUid(), campaign.NewUid());
        LycanthropeForm = form;
        ForgetMutations(); // those of the other form
    }

    /// <summary>Gives a lycanthrope an injection in place of the one it had, or takes it away (null).</summary>
    public void SetLycanthropeInjection(string? injection)
    {
        if (injection == LycanthropeInjection)
        {
            return;
        }

        if (LycanthropeForm is null)
        {
            throw new InvalidOperationException("Only a lycanthrope can get an injection.");
        }

        if (injection is not null && LycanthropeInjections.All(i => i.SkillId != injection))
        {
            throw new ArgumentException($"{injection} is not an injection.", nameof(injection));
        }

        InjectionUid = campaign.NewUid();
        LycanthropeInjection = injection;
    }

    /// <summary>Gives a lycanthrope the mutation that teaches <paramref name="skill"/>, or takes it back. The game sets no limit to their number.</summary>
    public void SetMutation(string skill, bool has)
    {
        if (LycanthropeMutations.All(m => m.SkillId != skill))
        {
            throw new ArgumentException($"{skill} is not a mutation this unit can get.", nameof(skill));
        }

        List<string> learnt = [.. LearntSkills.Where(s => s != skill)];
        if (has)
        {
            learnt.Add(skill);
        }

        SetSkills(learnt);
        Improvements.Sync();
    }

    /// <summary>
    /// Gives the unit the profession <paramref name="kind"/>, or changes to it, as the game does: the unit keeps its level in each profession,
    /// and only the current one is a trait. A profession met before comes back at its level; a new one starts at 1.
    /// </summary>
    public void SetJob(string kind)
    {
        Trait def = campaign.Catalog.FindTrait(kind) is { IsJob: true } d ? d : throw new ArgumentException($"{kind} is not a profession.", nameof(kind));
        if (Job?.Kind == kind)
        {
            return;
        }

        if (!jobsStored)
        {
            throw new NotSupportedException("This save does not keep professions.");
        }

        Require(UnitField.Traits, "traits");
        UnitTrait? trait = traits.FirstOrDefault(t => t.Kind == kind);
        if (trait is null && TraitRefusal is not null)
        {
            throw new NotSupportedException(TraitRefusal);
        }

        if (Job is { } old)
        {
            RemoveTrait(old); // refused, with nothing changed, when the rest of the save holds on to it
        }

        UnitJob job = jobs.FirstOrDefault(j => j.Kind == kind) ?? new UnitJob(this, kind, 1, def);
        if (!jobs.Contains(job))
        {
            jobs.Add(job);
        }

        if (trait is null)
        {
            trait = new UnitTrait(campaign.NewUid(), kind, 0, 0, def);
            traits.Add(trait);
        }

        trait.Level = job.Level;
        Job = trait;
    }

    /// <summary>Why <paramref name="trait"/> cannot go on this unit, or null when it can.</summary>
    public string? WhyNotAddTrait(Trait trait)
    {
        if (trait.IsJob)
        {
            return "A profession is given under Professions, not as a trait.";
        }

        if (trait.Id == LycanthropeTrait)
        {
            return "Lycanthropy is chosen on its own tab, not added as a trait.";
        }

        return UnitRules.TraitProblem(trait, [.. traits.Select(t => t.Kind)], campaign.Catalog.FindTrait);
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

    /// <summary>A new party member, as <see cref="Campaign.AddFighter"/> describes.</summary>
    internal static Unit Create(Campaign campaign, UnitClass unitClass, string name, bool woman, string? traitRefusal)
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
        unit.LoadJobs(null, []);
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
            _ = unit.AddTrait(trait);
        }

        return unit;
    }

    /// <summary>
    /// Called by the mapper after the traits are loaded: <paramref name="jobUid"/> is the trait the save points at as the current profession,
    /// <paramref name="levels"/> null when the save does not keep the unit's professions.
    /// </summary>
    internal void LoadJobs(int? jobUid, IEnumerable<(string Kind, int Level)>? levels)
    {
        Job = traits.FirstOrDefault(t => t.Uid == jobUid);
        jobsStored = levels is not null;
        jobs.AddRange((levels ?? []).Select(l => new UnitJob(this, l.Kind, l.Level, campaign.Catalog.FindTrait(l.Kind))));
    }

    /// <summary>Called by the mapper for a unit whose save keeps <see cref="UnitField.Lycanthropy"/>.</summary>
    internal void LoadLycanthropy(string? form, string? injection) => (LycanthropeForm, LycanthropeInjection) = (form, injection);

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
        traits.AddRange(saved);
    }

    private void Cure()
    {
        LycanthropeForm = null;
        LycanthropeInjection = null;
        ForgetMutations();
    }

    /// <summary>Drops the mutations the unit can no longer have.</summary>
    private void ForgetMutations()
    {
        HashSet<string> lost = [.. campaign.Catalog.LycanthropeMutations.Except(LycanthropeMutations).Select(m => m.SkillId!)];
        if (LearntSkills.Any(lost.Contains))
        {
            SetSkills([.. LearntSkills.Where(s => !lost.Contains(s))]);
            Improvements.Sync();
        }
    }

    private void Require(UnitField field, string name)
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
using Wortoles.Domain.GameData;

namespace Wortoles.Domain;

/// <summary>What the game defines, whatever any save holds: the items, traits, classes, Ways and recipes to find and choose from. It only answers lookups.</summary>
public sealed class GameCatalog
{
    private static readonly string[] LycanthropeClasses = ["Werewolf", "WerewolfBear"];

    private readonly Dictionary<string, Item> items = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Trait> traits = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UnitClass> classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Skill> skills = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Goal> goals = new(StringComparer.Ordinal);

    public IReadOnlyCollection<Item> Items
    {
        get => items.Values;
        init
        {
            items = value.ToDictionary(i => i.Kind, StringComparer.Ordinal);
            LycanthropeInjections = [.. value.Where(i => i is { Type: "Injection", Skill: not null, LeavesStatus: true })];
            LycanthropeMutations = [.. value.Where(i => i is { Type: "Injection", Skill: not null, LeavesStatus: false })];
        }
    }

    /// <summary>What a lycanthrope can be injected with, one at a time. The save names the injection like its skill.</summary>
    public IReadOnlyList<Item> LycanthropeInjections { get; private init; } = [];

    /// <summary>What teaches a lycanthrope a skill; some are for one form only.</summary>
    public IReadOnlyList<Item> LycanthropeMutations { get; private init; } = [];

    public IReadOnlyCollection<Trait> Traits
    {
        get => traits.Values;
        init => traits = value.ToDictionary(t => t.Id, StringComparer.Ordinal);
    }

    /// <summary>Unit classes: weapon classes and specializations.</summary>
    public IReadOnlyCollection<UnitClass> Classes
    {
        get => classes.Values;
        init => classes = value.ToDictionary(c => c.Id, StringComparer.Ordinal);
    }

    public IReadOnlyCollection<Skill> Skills
    {
        get => skills.Values;
        init => skills = value.ToDictionary(s => s.Id, StringComparer.Ordinal);
    }

    /// <summary>Class objectives (<c>goal</c> sheet).</summary>
    public IReadOnlyCollection<Goal> Goals
    {
        get => goals.Values;
        init => goals = value.ToDictionary(g => g.Id, StringComparer.Ordinal);
    }

    /// <summary>The Ways in the game's order, each with its challenges, knowledge and level rewards.</summary>
    public IReadOnlyList<Way> Ways { get; init; } = [];

    /// <summary>Every recipe and knowledge of the Compendium (the <c>craft</c> sheet), including the Ways' knowledge.</summary>
    public IReadOnlyList<Recipe> Recipes { get; init; } = [];

    /// <summary>The Compendium tabs in the game's order; the Ways' knowledge tools are not tabs (they live on the Ways page).</summary>
    public IReadOnlyList<Tool> Tools { get; init; } = [];

    /// <summary>Titles of the recipe sections, by <see cref="Recipe.Group"/>.</summary>
    public IReadOnlyDictionary<string, string> Groups { get; init; } = new Dictionary<string, string>();

    /// <summary>The xp a unit needs to leave each level, by the level the game shows; index 0 is unused.</summary>
    public IReadOnlyList<int> LevelXp { get; init; } = [];

    /// <summary>The language of the names and descriptions, as a two-letter ISO 639-1 code: <c>fr</c>, the game's own, when no translation could be read.</summary>
    public string Language { get; init; } = "en";

    /// <summary>For the log: why the usual copy of the translation was not used, and which one was instead, if any; null when all went well.</summary>
    public string? LanguageProblem { get; init; }

    /// <summary>
    /// The classes that can join the party: the weapon classes and their specializations, the animals the player can capture and the war horses.
    /// Bosses, story characters, foes' horses and plague carriers are left out, and so is a story copy of an animal (it has the same name).
    /// </summary>
    public IReadOnlyList<UnitClass> Recruits =>
    [
        .. classes.Values.Where(c => c.IsWeaponClass || (c.IsSpecialization && WeaponClassOf(c) is not null)),
        .. classes.Values.Where(c => c.Skills.Count > 0
            && ((c.IsTameable && (c.Flags & 1) != 0 && (c.Flags & 32768) == 0) || (c.IsMount && (c.IsSpecialization || (c.Family is null && c.Tier == 0)))))
            .DistinctBy(c => c.Name),
    ];

    /// <summary>Whether the names and descriptions are in this language, a two-letter ISO 639-1 code such as <c>en</c>.</summary>
    public bool HasLanguage(string code) => Language.Equals(code, StringComparison.OrdinalIgnoreCase);

    public Item? Find(string kind) => items.GetValueOrDefault(kind);

    public Trait? FindTrait(string id) => traits.GetValueOrDefault(id);

    public UnitClass? FindClass(string id) => classes.GetValueOrDefault(id);

    public Skill? FindSkill(string id) => skills.GetValueOrDefault(id);

    /// <summary>The first skill of a class that the game data knows, whose icon and text stand for the class.</summary>
    public Skill? FirstSkill(UnitClass unitClass) => unitClass.Skills.Select(s => FindSkill(s.Skill)).FirstOrDefault(s => s is not null);

    /// <summary>The weapon class that <paramref name="unitClass"/> is or specializes; null for an animal.</summary>
    public UnitClass? WeaponClassOf(UnitClass unitClass) =>
        unitClass.WeaponType is null ? null : classes.Values.FirstOrDefault(c => c.IsWeaponClass && c.WeaponType == unitClass.WeaponType);

    /// <summary>What a lycanthrope can turn into: the wolf and the bear.</summary>
    public IReadOnlyList<UnitClass> LycanthropeForms => [.. LycanthropeClasses.Select(FindClass).OfType<UnitClass>()];

    public Goal? FindGoal(string id) => goals.GetValueOrDefault(id);

    /// <summary>The title of a recipe section; the id itself when unknown.</summary>
    public string GroupName(string group) => Groups.GetValueOrDefault(group, group);
}
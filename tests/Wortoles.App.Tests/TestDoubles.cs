using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Tests;

/// <summary>Substitutes for the game install, so view-model tests run without Wartales.</summary>
internal static class TestDoubles
{
    private static readonly IconRef Icon = new("ui/x.png", 0, 0, 64, 64);

    /// <summary>A machine with no Wartales install and no saves.</summary>
    public static ISaveLocator NoGame()
    {
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns((string?)null);
        locator.ListSaves(Arg.Any<string>()).Returns([]);
        return locator;
    }

    /// <summary>A few traits and items, a Mace class tree and one Way, enough to drive the character sheet and Ways tab.</summary>
    public static GameCatalog FakeGame(IReadOnlyList<Way>? ways = null, params Item[] moreItems)
    {
        Dictionary<string, Trait> traits = new[]
        {
            new Trait("Strong", "Strong", "Strength up by ::value::.", 0, false, ["Sickly"]),
            new Trait("Sickly", "Sickly", null, 0, true, ["Strong"]),
            new Trait("Glouton", "Glutton", null, 0, true, []),
        }.ToDictionary(t => t.Id);
        Dictionary<string, UnitClass> classes = new[]
        {
            new UnitClass("Brute", "Brute", 0, "Mace", 2, [("Taunt", 0), ("Wrath", 0), ("FirstAid", 0), ("BraveDuel", 2), ("BraveVictory", 2), ("BraveSupport", 2), ("Cruelty", 5), ("ArmorBreaker", 5), ("Recklessness", 5)]),
            new UnitClass("Slayer", "Slayer", 0, null, 0, []), // a fighter of the fixture, for its attributes
            new UnitClass("Destroyer", "Destroyer", 1, "Mace", 32, [("WeakeningShock", null)]),
            new UnitClass("Smasher", "Smasher", 1, "Mace", 32, [("PoisonedImpact", null)]),
            new UnitClass("Horseman", "Cavalier", 0, "Lance", 0, [("PreciseMomentum", 2)]) { Goals = new Dictionary<string, IReadOnlyList<string>> { ["PreciseMomentum"] = ["HorsemanSkilltree21", "HorsemanSkilltree21_upgrade"] } },
            new UnitClass("Hussard", "Hussard", 1, "Lance", 32, [("CrucialPrep", 1)]) { Goals = new Dictionary<string, IReadOnlyList<string>> { ["CrucialPrep"] = ["HorsemanSkilltree11", "HorsemanSkilltree11_upgrade"] } },
            new UnitClass("Dragoon", "Dragoon", 1, "Lance", 32, [("StrategicStrike", 1)]) { Goals = new Dictionary<string, IReadOnlyList<string>> { ["StrategicStrike"] = ["HorsemanSkilltree12", "HorsemanSkilltree12_upgrade"] } },
            new UnitClass("Cuirassier", "Cuirassier", 1, "Lance", 32, [("SteelBulwark", 1)]) { Goals = new Dictionary<string, IReadOnlyList<string>> { ["SteelBulwark"] = ["HorsemanSkilltree13", "HorsemanSkilltree13_upgrade"] } },
            new UnitClass("Pony", "Pony", 0, null, 0, [("Crush", null), ("DraughtHorse", 3), ("WarHorse", 3), ("Tireless", 5), ("Vigour", 5), ("Racking", 5)])
            {
                Requires = new Dictionary<string, string> { ["Tireless"] = "DraughtHorse", ["Vigour"] = "WarHorse", ["Racking"] = "WarHorse" },
            },
        }.ToDictionary(c => c.Id);
        ways ??=
        [
            new Way("PathMight", "Might", "The way of strength", null, [new Challenge("Blacksmith01", 1, "Blacksmith I", null, 5)],
                [new Knowledge("TestA", "Alpha", null, null, []), new Knowledge("TestB", "Beta", null, null, ["TestA"])],
                [new WayReward(2, "Sturdy", "More health"), new WayReward(5, null, "A second wind")]),
        ];
        Recipe[] recipes =
        [
            new Recipe("RunAbility", "Knowledge", "KnowledgeBase", 0, [], [new RecipeItem("Knowledge", 1)], []),
            new Recipe("EnduranceTraining", "Knowledge", "KnowledgeAdvanced", 0, [], [new RecipeItem("Knowledge", 2)], ["RunAbility"]),
            new Recipe("Piton", "Workshop", "TinkererVarious", 1, [new RecipeItem("IronOre", 1)], [], []),
            new Recipe("Ascetism", "PathMightKnowledge", null, 0, [], [], []),
        ];
        Dictionary<string, int> unitBase = new()
        {
            ["Strength"] = 5,
            ["Dexterity"] = 4,
            ["Constitution"] = 9,
            ["Willpower"] = 10,
            ["CritHitPercent"] = 0,
            ["Movement"] = 10,
        };

        Item[] items =
        [
            new Item("Bread", "Bread", "Food", Icon, 1, 1),
            new Item("TestArmor", "Armor", "ArmorMedium", Icon, 1, 2),
            new Item("TestHuge", "Huge", "Food", Icon, 99, 1), // wider than any chest
            new Item("RunAbility", "RunAbility", "Command", Icon, 1, 1), // knowledge is a Command item in the game
            new Item("EnduranceTraining", "EnduranceTraining", "Command", Icon, 1, 1),
        ];
        GameCatalog game = new()
        {
            Items = [.. items, .. moreItems],
            Traits = traits.Values,
            Classes = [.. classes.Values.Select(c => c with { BaseAttributes = unitBase })],
            Skills = [.. classes.Values.SelectMany(c => c.Skills).Select(s => new Skill(s.Skill, s.Skill, null, null, null, s.Skill is "Taunt" or "CrucialPrep" or "StrategicStrike" ? 2 : 1))],
            Goals = [.. classes.Values.SelectMany(c => c.Goals.Values).SelectMany(g => g).Select(Goal)],
            Ways = ways,
            Recipes = recipes,
            Tools = [new Tool("Knowledge", "Knowledge"), new Tool("Workshop", "Workshop")],
            Groups = recipes.Select(r => r.Group).OfType<string>().Distinct().ToDictionary(g => g, g => "Group " + g),
            LevelXp = [.. Enumerable.Repeat(200, 15)],
        };
        return game;
    }

    private static Goal Goal(string id) =>
        new(id, [new GoalCond("Unit_TurnsEnded", 1, [new GoalCond("Unit_AdjacentEnemies", id.EndsWith("_upgrade", StringComparison.Ordinal) ? 2 : 1, [])])]);
}
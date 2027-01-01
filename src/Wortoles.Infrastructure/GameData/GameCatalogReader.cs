using System.Text.Json;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData.Sheets;
using Wortoles.Infrastructure.GameData.Texts;

namespace Wortoles.Infrastructure.GameData;

public sealed class GameCatalogReader(IGameTranslator translator) : IGameCatalogReader
{
    public GameCatalog Read(byte[] data, IGameTexts texts)
    {
        using JsonDocument cdb = JsonDocument.Parse(data);
        Dictionary<string, Item> items = ItemSheet.Read(cdb);
        Dictionary<string, Trait> traits = TraitSheet.Read(cdb);
        Dictionary<string, UnitClass> classes = UnitClassSheet.Read(cdb);
        Dictionary<string, Skill> skills = SkillSheet.Read(cdb);
        Dictionary<string, string> groups = CraftSheet.ReadGroups(cdb);
        if (!texts.IsEmpty)
        {
            translator.TranslateItems(items, texts);
            translator.TranslateTraits(traits, texts);
            translator.TranslateClasses(classes, texts);
            translator.TranslateSkills(skills, texts);
            translator.TranslateGroups(groups, texts);
            SkillSheet.AddNotes(skills, cdb, texts);
        }

        ItemSheet.NameRecipes(items, cdb);
        ItemSheet.Describe(items, skills, cdb, texts);
        List<Way> ways = WaySheet.Read(cdb, items);
        List<Recipe> recipes = CraftSheet.ReadRecipes(cdb);
        return new GameCatalog
        {
            Items = items.Values,
            Traits = traits.Values,
            Classes = classes.Values,
            Skills = skills.Values,
            Goals = GoalSheet.Read(cdb, texts).Values,
            Ways = texts.IsEmpty ? ways : translator.TranslateWays(ways, texts),
            Recipes = recipes,
            Tools = CraftSheet.ReadTools(recipes, items),
            Groups = groups,
            LevelXp = ConstantSheet.ReadLevelXp(cdb),
            Language = texts.Language,
            LanguageProblem = texts.Problem,
        };
    }
}
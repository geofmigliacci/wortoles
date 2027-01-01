using Wortoles.Domain.GameData;

namespace Wortoles.Infrastructure.GameData.Texts;

/// <summary>Puts the game's texts in place of the French of its data file; what the texts do not cover stays as it is.</summary>
public interface IGameTranslator
{
    void TranslateItems(IDictionary<string, Item> items, IGameTexts texts);

    void TranslateTraits(IDictionary<string, Trait> traits, IGameTexts texts);

    void TranslateClasses(IDictionary<string, UnitClass> classes, IGameTexts texts);

    void TranslateSkills(IDictionary<string, Skill> skills, IGameTexts texts);

    /// <summary>The titles of the recipe sections.</summary>
    void TranslateGroups(IDictionary<string, string> groups, IGameTexts texts);

    /// <summary>The Ways with their challenges and rewards; their knowledge is named after its items.</summary>
    IReadOnlyList<Way> TranslateWays(IReadOnlyList<Way> ways, IGameTexts texts);
}
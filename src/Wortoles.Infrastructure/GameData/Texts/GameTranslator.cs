using System.Globalization;
using System.Text.RegularExpressions;

using Wortoles.Domain.GameData;

namespace Wortoles.Infrastructure.GameData.Texts;

public sealed class GameTranslator : IGameTranslator
{
    public void TranslateItems(IDictionary<string, Item> items, IGameTexts texts)
    {
        string NameOf(string id) => texts.Find("item", id)?.Name ?? (items.TryGetValue(id, out Item? item) ? item.Name : id);

        // A text can name another item by id, as in "<item>OilBrave</item> Concentrate".
        string? Named(string? text) => GameMarkup.Clean(text is null ? null : Regex.Replace(text, @"<item>(\w+)</item>", m => NameOf(m.Groups[1].Value)));

        foreach (GameTextEntry e in texts.Sheet("item"))
        {
            if (items.TryGetValue(e.Id, out Item? item))
            {
                items[e.Id] = item with { Name = Named(e.Name) ?? item.Name, Description = Named(e.Description) ?? item.Description };
            }
        }
    }

    public void TranslateTraits(IDictionary<string, Trait> traits, IGameTexts texts)
    {
        foreach (GameTextEntry e in texts.Sheet("trait"))
        {
            if (traits.TryGetValue(e.Id, out Trait? trait))
            {
                string? description = GameMarkup.Clean(e.Description) ?? trait.Description;
                traits[e.Id] = trait with
                {
                    Name = GameMarkup.Clean(e.Name) ?? trait.Name,
                    Description = GameText.Fill(description, GameText.NumbersOf(trait.LevelVars is null ? trait.Vars : null), texts.Names),
                };
            }
        }
    }

    public void TranslateClasses(IDictionary<string, UnitClass> classes, IGameTexts texts)
    {
        foreach (GameTextEntry e in texts.Sheet("unitClass"))
        {
            if (classes.TryGetValue(e.Id, out UnitClass? unitClass))
            {
                classes[e.Id] = unitClass with { Name = GameMarkup.Clean(e.Name) ?? unitClass.Name };
            }
        }
    }

    public void TranslateSkills(IDictionary<string, Skill> skills, IGameTexts texts)
    {
        foreach (GameTextEntry e in texts.Sheet("skill"))
        {
            if (skills.TryGetValue(e.Id, out Skill? skill))
            {
                string? description = GameMarkup.Clean(e.Description) ?? skill.Description;
                skills[e.Id] = skill with
                {
                    Name = GameText.Fill(GameMarkup.Clean(e.Name), _ => null, texts.Names) ?? skill.Name,
                    Description = GameText.Fill(description, GameText.NumbersOf(skill.Vars), texts.Names),
                };
            }
        }
    }

    public void TranslateGroups(IDictionary<string, string> groups, IGameTexts texts)
    {
        foreach (GameTextEntry e in texts.Sheet("icon"))
        {
            if (groups.ContainsKey(e.Id) && GameMarkup.Clean(e.Text) is { } title)
            {
                groups[e.Id] = title;
            }
        }
    }

    public IReadOnlyList<Way> TranslateWays(IReadOnlyList<Way> ways, IGameTexts texts) =>
        [.. ways.Select(w =>
        {
            GameTextEntry? e = texts.Find("icon", w.Id);
            return w with
            {
                Name = GameMarkup.Clean(e?.Text) ?? w.Name,
                Description = GameMarkup.Clean(e?.Description) ?? w.Description,
                Rewards = [.. w.Rewards.Select(r => Translate(r, w.Id, texts))],
                Challenges = [.. w.Challenges.Select(c => Translate(c, texts))],
            };
        })];

    private static WayReward Translate(WayReward reward, string way, IGameTexts texts)
    {
        string? text = reward.BonusId is null ? null : GameMarkup.Clean(texts.Find("bonus", reward.BonusId)?.Description);
        return reward with
        {
            Title = GameMarkup.Clean(texts.RewardTitle(way, reward.Level)) ?? reward.Title,
            Text = GameText.Fill(text ?? reward.Text, reward.Value, texts.Names),
        };
    }

    private static Challenge Translate(Challenge challenge, IGameTexts texts)
    {
        GameTextEntry? e = texts.Find("counter", challenge.Id);
        string? description = GameMarkup.Clean(e?.Description)?.Replace("::value::", challenge.Target.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        return challenge with { Name = GameMarkup.Clean(e?.Name) ?? challenge.Name, Description = description ?? challenge.Description };
    }
}
using System.Text.Json;
using System.Xml.Linq;

using Wortoles.Domain.Compendium;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Players;
using Wortoles.Format.Container;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.GameData.Sheets;
using Wortoles.Infrastructure.GameData.Texts;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests.Compendium;

public class CompendiumTests
{
    private const string Cdb = """
        {"sheets":[
          {"name":"icon","lines":[{"id":"TinkererVarious","text":"Divers"},{"id":"Other","text":"Autre"}]},
          {"name":"craft","lines":[
            {"item":"RunAbility","tool":"Knowledge","group":"KnowledgeBase","jobLevel":0,"recipe":[],"props":{},"learnCost":[{"qty":1,"item":"Knowledge"}]},
            {"item":"Endurance","tool":"Knowledge","group":"KnowledgeAdvanced","jobLevel":0,"recipe":[],"props":{"require":[{"item":"RunAbility"}]},"learnCost":[{"qty":2,"item":"Knowledge"}]},
            {"item":"Piton","tool":"Workshop","group":"TinkererVarious","jobLevel":1,"recipe":[{"qty":1,"item":"IronOre"},{"qty":2,"item":"Rope"}],"props":{},"learnCost":[]},
            {"item":"Sword","tool":"Anvil","jobLevel":3,"recipe":[],"props":{},"learnCost":[]},
            {"item":"Ascetism","tool":"PathMightKnowledge","jobLevel":0,"recipe":[],"props":{},"learnCost":[]}]}]}
        """;

    private const string StatusEnum = "st.player.RecipeStatus";

    private static readonly Dictionary<string, Item> Items = new()
    {
        ["Workshop"] = new Item("Workshop", "Workshop", null, null, 1, 1),
        ["Knowledge"] = new Item("Knowledge", "Knowledge", null, null, 1, 1),
    };

    [Fact]
    public void Parse_ReadsRecipes_ToolsAndGroupTitles()
    {
        using JsonDocument doc = JsonDocument.Parse(Cdb);

        List<Recipe> recipes = CraftSheet.ReadRecipes(doc);
        List<Tool> tools = CraftSheet.ReadTools(recipes, Items);
        Dictionary<string, string> groups = CraftSheet.ReadGroups(doc);

        recipes.Should().HaveCount(5);
        Recipe piton = recipes.Single(r => r.Item == "Piton");
        (piton.Tool, piton.Group, piton.JobLevel).Should().Be(("Workshop", "TinkererVarious", 1));
        piton.Ingredients.Should().Equal(new RecipeItem("IronOre", 1), new RecipeItem("Rope", 2));
        recipes.Single(r => r.Item == "Endurance").LearnCost.Should().Equal(new RecipeItem("Knowledge", 2));
        recipes.Single(r => r.Item == "Endurance").Require.Should().Equal("RunAbility");
        recipes.Single(r => r.Item == "Sword").Group.Should().BeNull();
        tools.Select(t => t.Id).Should().Equal(["Knowledge", "Workshop", "Anvil"], "Knowledge comes first and the Ways' knowledge is left out");
        (tools[1].Name, tools[2].Name).Should().Be(("Workshop", "Anvil"), "a tool without an item row keeps its id");

        new GameTranslator().TranslateGroups(groups, new GameTexts("en", XDocument.Parse("<r><sheet name=\"icon\"><TinkererVarious><text>Miscellaneous</text></TinkererVarious></sheet></r>")));
        (groups["TinkererVarious"], groups["Other"]).Should().Be(("Miscellaneous", "Autre"), "a title stays French until English has one");
    }

    [Fact]
    public void Rules_PrerequisitesAndTheFreeStartRecipes()
    {
        Recipe run = new("RunAbility", "Knowledge", null, 0, [], [new RecipeItem("Knowledge", 1)], []);
        Recipe endurance = new("Endurance", "Knowledge", null, 0, [], [new RecipeItem("Knowledge", 2)], ["RunAbility"]);
        Recipe piton = new("Piton", "Workshop", null, 1, [], [], []);
        Dictionary<string, RecipeState> none = [];
        Dictionary<string, RecipeState> learned = new() { ["RunAbility"] = RecipeState.Learned };

        CompendiumRules.WhyNotLearn(endurance, none, id => id).Should().Be("Requires RunAbility");
        CompendiumRules.WhyNotLearn(endurance, new Dictionary<string, RecipeState> { ["RunAbility"] = RecipeState.Unlocked }, id => id).Should().Be("Requires RunAbility");
        CompendiumRules.WhyNotLearn(endurance, learned, id => id).Should().BeNull();
        CompendiumRules.WhyNotForget(run, [run, endurance], new Dictionary<string, RecipeState> { ["RunAbility"] = RecipeState.Learned, ["Endurance"] = RecipeState.Learned }, id => id).Should().Be("Endurance needs it");
        CompendiumRules.WhyNotForget(run, [run, endurance], learned, id => id).Should().BeNull();
        (piton.AvailableFromStart, run.AvailableFromStart, endurance.AvailableFromStart).Should().Be((true, false, false));
    }

    [Fact]
    public void SetState_RoundTrips_ForEveryState()
    {
        SaveDocument d = Open();
        PlayerCompendium p = d.Campaign.Host.Compendium!;
        int count = p.Status.Count;
        string learned = p.Status.First(kv => kv.Value == RecipeState.Learned).Key;
        string other = p.Status.Last(kv => kv.Value == RecipeState.Learned).Key;

        p.SetState(learned, RecipeState.Unlocked);
        p.SetState(other, RecipeState.Unknown);
        p.SetState("BrandNewRecipe", RecipeState.Learned);
        PlayerCompendium after = Fixtures.RoundTrip(d).Campaign.Host.Compendium!;

        after.Status[learned].Should().Be(RecipeState.Unlocked);
        after.Status.Should().NotContainKey(other);
        after.Status["BrandNewRecipe"].Should().Be(RecipeState.Learned);
        after.Status.Should().HaveCount(count);
        after.Crafted.Should().BeEquivalentTo(p.Crafted);
    }

    [Fact]
    public void SetState_OnASaveThatNeverStoredAStatus_AddsTheEnumToTheHeader_OnlyWhenOneIsKept()
    {
        SaveDocument d = WithoutAnyStatus();
        PlayerCompendium p = d.Campaign.Host.Compendium!;
        p.Status.Should().BeEmpty();
        Schemas(d).Should().NotContain(c => c.Name == StatusEnum, "that is how the game writes a save with no learned recipe");

        p.SetState("HealthCheck", RecipeState.Learned);
        p.SetState("HealthCheck", RecipeState.Unknown);
        Fixtures.RoundTrip(d).File.Body.Should().Equal(d.File.Body, "an entry left unknown adds nothing to the header");

        p.SetState("RunAbility", RecipeState.Unlocked);
        p.SetState("Endurance", RecipeState.Learned);
        SaveDocument back = Fixtures.RoundTrip(d);

        back.Campaign.Host.Compendium!.Status.Should().Equal(new Dictionary<string, RecipeState> { ["RunAbility"] = RecipeState.Unlocked, ["Endurance"] = RecipeState.Learned });
        Schemas(back).Single(c => c.Name == StatusEnum).Names.Should().Equal("Unlocked", "Learned");
        Schemas(back).Should().HaveCount(Schemas(d).Count + 1);
        Fixtures.RoundTrip(back).Campaign.Host.Compendium!.Status.Should().HaveCount(2, "the added entry is a normal header from then on");
    }

    [Fact]
    public void SetToolUnlocked_OpensAndClosesTabs_AndKeepsTheOtherEntries()
    {
        SaveDocument d = Open();
        PlayerCompendium p = d.Campaign.Host.Compendium!;
        List<string> original = [.. p.UnlockedTools!];
        original.Should().Contain("Workshop");
        string closed = original.First(t => t != "Workshop");
        Dictionary<string, RecipeState> status = new(p.Status);

        p.SetToolUnlocked("Beehive", true);
        p.SetToolUnlocked(closed, false);
        p.SetToolUnlocked("Beehive", true);
        PlayerCompendium after = Fixtures.RoundTrip(d).Campaign.Host.Compendium!;

        after.UnlockedTools.Should().Equal(original.Where(t => t != closed).Append("Beehive"));
        after.Status.Should().Equal(status);

        foreach (string tool in p.UnlockedTools!.ToList())
        {
            p.SetToolUnlocked(tool, false);
        }

        Fixtures.RoundTrip(d).Campaign.Host.Compendium!.UnlockedTools.Should().BeEmpty();
    }

    [Fact]
    public void Refuses_BlankIds_RepeatedKnowledge_AndLearningBeforeThePrerequisite()
    {
        Player host = Open().Campaign.Host;
        PlayerCompendium p = host.Compendium!;
        Recipe blocked = TestGame.Data.Recipes.First(r => p.StateOf(r.Item) != RecipeState.Learned && p.WhyNotLearn(r) is not null);
        RecipeState before = p.StateOf(blocked.Item);

        p.Invoking(x => x.SetState(blocked.Item, RecipeState.Learned)).Should().Throw<InvalidOperationException>().WithMessage("Requires *");
        p.StateOf(blocked.Item).Should().Be(before);
        p.Invoking(x => x.SetState(" ", RecipeState.Learned)).Should().Throw<ArgumentException>();
        p.Invoking(x => x.SetToolUnlocked(" ", true)).Should().Throw<ArgumentException>();
        host.Invoking(h => h.SetLearnt(["X", "X"])).Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ARequirementFromAnotherTab_IsNamedWithItsTab()
    {
        PlayerCompendium p = Open().Campaign.Host.Compendium!;
        p.SetState("BeltAccOilHemorraghe", RecipeState.Unknown);

        // The game writes this name as "<item>OilHemorraghe1</item> Concentrate".
        p.WhyNotLearn(TestGame.Data.Recipes.First(r => r.Item == "BleedingMastery"))
            .Should().Be("Requires Bleeding Oil I Concentrate (Apothecary Table tab)");
    }

    [Fact]
    public void Knowledge_AndTheCompendium_StayInStep()
    {
        SaveDocument d = Open();
        Player host = d.Campaign.Host;
        string fresh = TestGame.Data.Recipes.First(r => r.Tool == CompendiumRules.KnowledgeTool && !host.Learnt.Contains(r.Item)).Item;
        string known = host.Learnt.First(IsKnowledge);

        host.Compendium!.SetState(fresh, RecipeState.Learned);
        host.Compendium.SetState(known, RecipeState.Unlocked);
        SaveDocument back = Fixtures.RoundTrip(d);

        Player after = back.Campaign.Host;
        after.Learnt.Should().Contain(fresh).And.NotContain(known);
        (after.Compendium!.Status[fresh], after.Compendium.Status[known]).Should().Be((RecipeState.Learned, RecipeState.Unlocked));

        // The other way round: what a Way learns or forgets.
        string forgotten = after.Learnt[0];
        string[] ids = [.. after.Learnt.Skip(1), "BrandNewKnowledge"];
        after.SetLearnt(ids);
        Player last = Fixtures.RoundTrip(back).Campaign.Host;

        last.Learnt.Should().Equal(ids);
        (last.Compendium!.Status["BrandNewKnowledge"], last.Compendium.Status[forgotten]).Should().Be((RecipeState.Learned, RecipeState.Unlocked));
    }

    [Fact]
    public void LearnedKnowledge_IsMarkedCraftedAsTheGameDoes_UntilForgotten()
    {
        SaveDocument d = Open();
        Player host = d.Campaign.Host;
        List<string> before = [.. host.Compendium!.Crafted];
        List<string> learnt = [.. host.Learnt];
        string fromTab = TestGame.Data.Recipes.First(r => r.Tool == CompendiumRules.KnowledgeTool && !learnt.Contains(r.Item) && host.Compendium.WhyNotLearn(r) is null).Item;
        string fromWay = TestGame.Data.Recipes.First(r => r.Tool.StartsWith("Path", StringComparison.Ordinal) && !learnt.Contains(r.Item)).Item;

        host.Compendium.SetState(fromTab, RecipeState.Learned);
        host.SetLearnt([.. host.Learnt, fromWay]);
        SaveDocument back = Fixtures.RoundTrip(d);

        Player after = back.Campaign.Host;
        after.Compendium!.Crafted.Should().BeEquivalentTo([.. before, fromTab, fromWay]);

        after.Compendium.SetState(fromTab, RecipeState.Unknown);
        after.SetLearnt([.. after.Learnt.Where(id => id != fromWay)]);

        Fixtures.RoundTrip(back).Campaign.Host.Compendium!.Crafted.Should().BeEquivalentTo(before);
    }

    private static SaveDocument Open() => Fixtures.Open(Fixtures.ThreePlayers);

    private static bool IsKnowledge(string id) => TestGame.Data.Recipes.Any(r => r.Item == id && r.Tool == CompendiumRules.KnowledgeTool);

    /// <summary>A save as the game writes it before any recipe was learned: no status stored, and the enum absent from the header.</summary>
    private static SaveDocument WithoutAnyStatus()
    {
        SaveDocument d = Open();
        foreach (string id in d.Campaign.Host.Compendium!.Status.Keys.ToList())
        {
            d.Campaign.Host.Compendium!.SetState(id, RecipeState.Unknown);
        }

        SaveFile file = d.Build();
        byte[] body = file.Body;
        HxbitHeader h = HxbitHeader.Parse(body);
        ClassSchema e = h.Classes.Single(c => c.Name == StatusEnum);
        byte[] listEntry = [.. EditPlan.WStr(StatusEnum), 0, 0, 0x29, 0x50, 0x75, 0x0C];
        byte[] schema = [.. EditPlan.WInt(e.Uid), 0, 3, .. EditPlan.WStr("Unlocked"), .. EditPlan.WStr("Learned"), 3, 0, 0];
        int listAt = body.AsSpan(0, h.ListEnd).IndexOf(listEntry);
        int schemaAt = h.LengthAt + 1 + body.AsSpan(h.LengthAt + 1, h.GraphAt - h.LengthAt - 1).IndexOf(schema);
        EditPlan plan = new();
        plan.Add(new Splice(listAt, listEntry.Length, []));
        plan.Add(new Splice(h.LengthAt, body[h.LengthAt] == 0x80 ? 5 : 1, EditPlan.WInt(h.BlockLength - schema.Length)));
        plan.Add(new Splice(schemaAt, schema.Length, []));
        file.Body = plan.Apply(body);
        SaveContainer container = new();
        return Fixtures.Load(container.Read(container.Write(file)));
    }

    private static List<ClassSchema> Schemas(SaveDocument d) => [.. HxbitHeader.Parse(d.File.Body).Classes];
}
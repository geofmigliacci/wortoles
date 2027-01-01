using System.Text;
using System.Text.RegularExpressions;

using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Install;

namespace Wortoles.Infrastructure.Tests.GameData;

public sealed class GameDataTests : IDisposable
{
    private const string Cdb = """
        {"sheets":[{"name":"item","lines":[
          {"id":"Bread","name":"Pain","type":"Food","icon":{"file":"ui/atlas.png","size":64,"x":2,"y":1}},
          {"id":"Plate","name":"Plastron","type":"ArmorHeavy","icon":{"file":"ui/atlas.png","size":64,"x":0,"y":0,"height":2}},
          {"id":"NoIcon","type":"Other"}]},
          {"name":"other","lines":[{"id":"Ignored"}]}]}
        """;

    private const string StatsCdb = """
        {"sheets":[
          {"name":"itemType","lines":[
            {"id":"Sword","parentType":"Weapon","props":{"baseBonusDefault":"SwordBase"}},
            {"id":"Sword2H","parentType":"Sword"},
            {"id":"Food"}]},
          {"name":"item","lines":[
            {"id":"SwordBase","type":"Sword","baseBonus":[{"attribute":"Strength","value":3,"upValue":57}]},
            {"id":"Longsword","type":"Sword2H","name":"Epee","desc":"<b>Longue</b> lame"},
            {"id":"Dagger","type":"Sword","baseBonus":[{"attribute":"Dexterity","value":2.5,"upValue":0}]},
            {"id":"Bread","type":"Food"}]}]}
        """;

    private static readonly byte[] Png = [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3];

    private readonly string dir = Directory.CreateTempSubdirectory().FullName;

    public GameDataTests() => TestPak.Write(
        Path.Combine(dir, "res.pak"),
        ("data.cdb", Encoding.UTF8.GetBytes(Cdb)),
        ("ui/atlas.png", Png));

    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public async Task Load_ReadsItemsWithNamesIconsAndSizes()
    {
        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        data.Items.Count.Should().Be(3);

        Item plate = data.Find("Plate")!;
        (plate.Name, plate.Type, plate.Cols, plate.Rows).Should().Be(("Plastron", "ArmorHeavy", 1, 2));
        plate.Icon.Should().Be(new IconRef("ui/atlas.png", 0, 0, 64, 128));

        Item bread = data.Find("Bread")!;
        bread.Name.Should().Be("Pain");
        bread.Icon.Should().Be(new IconRef("ui/atlas.png", 128, 64, 64, 64));
        (bread.Cols, bread.Rows).Should().Be((1, 1));

        (data.Find("NoIcon")!.Name, data.Find("NoIcon")!.Icon).Should().Be(("NoIcon", null));
    }

    [Fact]
    public async Task Load_StatsComeFromTheItemOrTheTypeDefault()
    {
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(StatsCdb)));
        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        data.Find("Longsword")!.Stats.Should().Equal(new ItemStat("Strength", 3, 57)); // inherited through Sword2H -> Sword
        data.Find("Dagger")!.Stats.Should().Equal(new ItemStat("Strength", 3, 57), new ItemStat("Dexterity", 2.5, 0)); // what the type adds, then its own list
        data.Find("Bread")!.Stats!.Should().BeEmpty();
        data.Find("Longsword")!.Description.Should().Be("Longue lame"); // markup stripped
    }

    [Fact]
    public async Task Load_KeepsTheLastRow_WhenTheGameFilesRepeatAnId()
    {
        const string RepeatedCdb = """
            {"sheets":[
              {"name":"itemType","lines":[{"id":"ArmorHeavy","name":"Old"},{"id":"ArmorHeavy","name":"Heavy"}]},
              {"name":"attribute","lines":[{"id":"Armor","name":"Old"},{"id":"Armor","name":"Armour"}]},
              {"name":"icon","lines":[{"id":"PathMight","text":"Old"},{"id":"PathMight","text":"Power"}]},
              {"name":"constant","lines":[{"id":"PathMight"},{"id":"PathMight"}]},
              {"name":"item","lines":[
                {"id":"HeavyArmorUncoCompanions","type":"ArmorHeavy","desc":"::value::","props":{"value":1}},
                {"id":"HeavyArmorUncoCompanions","type":"ArmorHeavy","desc":"::value::","props":{"value":2},"baseBonus":[{"attribute":"Armor","value":9}]}]}]}
            """;
        const string RepeatedTexts = """
            <cdb>
              <sheet name="goal"><G><desc>a</desc></G><G><desc>b</desc></G></sheet>
              <sheet name="status"><S><name>a</name></S><S><name>b</name></S></sheet>
            </cdb>
            """;
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(RepeatedCdb)), ("lang/export_en.xml", Encoding.UTF8.GetBytes(RepeatedTexts)));

        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        Item armor = data.Items.Should().ContainSingle().Subject;
        (armor.Kind, armor.TypeName, armor.Description).Should().Be(("HeavyArmorUncoCompanions", "Heavy", "2"));
        armor.Stats.Should().ContainSingle().Which.Name.Should().Be("Armour");
    }

    [Fact]
    public async Task Load_EnglishExportReplacesNamesAndDescriptions()
    {
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(StatsCdb)));
        Directory.CreateDirectory(Path.Combine(dir, "base"));
        File.WriteAllText(Path.Combine(dir, "base", "export_en.xml"), """
            <cdb><sheet name="item">
              <Longsword><name>Longsword</name><desc>A &lt;i&gt;long&lt;/i&gt; blade.</desc></Longsword>
              <Unknown><name>Ghost</name></Unknown>
            </sheet></cdb>
            """);
        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        Item sword = data.Find("Longsword")!;
        (sword.Name, sword.Description).Should().Be(("Longsword", "A long blade."));
        data.Find("Unknown").Should().BeNull();
        data.Items.Count.Should().Be(4);
    }

    [Theory]
    [InlineData("res1.pak")]
    [InlineData("lang/export_en.xml")]
    [InlineData("res/lang/export_en.xml")]
    [InlineData("export_en.xml")]
    public async Task Load_FindsTheEnglishTextsElsewhere_WhenResPakHasABrokenCopy(string place)
    {
        byte[] texts = "<cdb><sheet name=\"item\"><Longsword><name>English sword</name></Longsword></sheet></cdb>"u8.ToArray();
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(StatsCdb)), ("lang/export_en.xml", "<cdb><sheet"u8.ToArray()));
        File.WriteAllText(Path.Combine(dir, "other.pak"), "not an archive");
        string path = Path.Combine(dir, place);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (place.EndsWith(".pak", StringComparison.Ordinal))
        {
            TestPak.Write(path, ("lang/export_en.xml", texts));
        }
        else
        {
            File.WriteAllBytes(path, texts);
        }

        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        data.Find("Longsword")!.Name.Should().Be("English sword");
        data.HasLanguage("en").Should().BeTrue();
        data.LanguageProblem.Should().StartWith("res.pak: XmlException").And.EndWith($"{place}: used");
    }

    [Fact]
    public async Task Load_ReadsEntities_AsTheGameDoes()
    {
        byte[] texts = "<cdb><sheet name=\"item\"><Longsword><name>Cut & thrust &amp; parry &#38; &lt;b&gt;win&lt;/b&gt; &Co; R&D &AMP; &Quot;&#X26;&apos;</name></Longsword></sheet></cdb>"u8.ToArray();
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(StatsCdb)), ("lang/export_en.xml", texts));

        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        data.Find("Longsword")!.Name.Should().Be("Cut & thrust & parry & win &co; R&D & \"&'");
        (data.Language, data.LanguageProblem).Should().Be(("en", null));
    }

    [Fact]
    public async Task Load_SaysThatTheEnglishTextsHoldNothing()
    {
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(StatsCdb)), ("lang/export_en.xml", "<cdb><sheet name=\"item\"/></cdb>"u8.ToArray()));

        GameCatalog data = (await TestGame.Loader(new FakeGame(dir)).LoadAsync())!;

        data.HasLanguage("en").Should().BeFalse();
        data.LanguageProblem.Should().StartWith("res.pak: holds no text");
    }

    [Fact]
    public async Task ReadAtlas_ReturnsPngFromResPak()
    {
        GameDataService data = TestGame.Loader(new FakeGame(dir));
        await data.LoadAsync();
        data.ReadAtlas("ui/atlas.png").Should().Equal(Png);
        data.ReadAtlas("ui/missing.png").Should().BeNull();
    }

    [Fact]
    public async Task ReadAtlas_TakesAssetsPakFirst_AlsoWhenPicturesAreReadAtTheSameTime()
    {
        byte[] fromAssets = [.. Png, 4];
        TestPak.Write(Path.Combine(dir, "res.pak"), ("data.cdb", Encoding.UTF8.GetBytes(Cdb)), ("ui/atlas.png", Png), ("ui/res.png", Png));
        TestPak.Write(Path.Combine(dir, "assets.pak"), ("ui/atlas.png", fromAssets));
        GameDataService data = TestGame.Loader(new FakeGame(dir));
        data.ReadAtlas("ui/atlas.png").Should().BeNull("the game is not loaded yet");
        await data.LoadAsync();

        byte[]?[] read = new byte[]?[200];
        Parallel.For(0, read.Length, i => read[i] = data.ReadAtlas(i % 2 == 0 ? "ui/atlas.png" : "ui/res.png"));

        read.Where((_, i) => i % 2 == 0).Should().OnlyContain(b => b!.SequenceEqual(fromAssets));
        read.Where((_, i) => i % 2 == 1).Should().OnlyContain(b => b!.SequenceEqual(Png));
    }

    [Fact]
    public async Task Load_TriesAgain_OnceTheGameIsFound()
    {
        ISaveLocator locator = Substitute.For<ISaveLocator>();
        locator.FindGameDir().Returns(null, Path.Combine(dir, "without-res-pak"), dir);
        GameDataService data = TestGame.Loader(locator);

        (await data.LoadAsync()).Should().BeNull();
        (await data.LoadAsync()).Should().BeNull();
        GameCatalog found = (await data.LoadAsync())!;

        found.Items.Should().HaveCount(3);
        (await data.LoadAsync()).Should().BeSameAs(found, "the game is read once");
    }

    [Fact]
    public async Task Snapshot_LoadsTheWholeCatalog()
    {
        GameCatalog data = await TestGame.LoadAsync();

        (data.Language, data.LanguageProblem).Should().Be(("en", null));
        data.Items.Count.Should().BeGreaterThan(1000);
        data.Find("MediumArmorCommonInquisition")!.Rows.Should().Be(2);
        (data.Find("DaggerCommonOutlaws")!.Rarity, data.Find("HeavyArmorLegendaryG3Champion")!.Rarity).Should().Be((0, 3));
        data.Classes.Should().Contain(c => c.Id == "Pony");
        data.Ways.Should().NotBeEmpty();
        data.Recipes.Should().NotBeEmpty();
        data.Tools.Should().NotBeEmpty();
        data.GroupName("NoSuchGroup").Should().Be("NoSuchGroup"); // unknown groups show their id
        data.FindClass("Brute")!.BaseAttributes.Should().ContainKey("Strength");
    }

    [Theory]
    [InlineData("BraveVictory", "Every time this unit kills an enemy, you gain 1 Temporary Valour Point.")] // an icon stands for the words
    [InlineData("ArenaGritBonusOnKill", "The death of an enemy generates ")]
    [InlineData("AnimAccFriendship", "The animal wearing it generates ")]
    [InlineData("SteelAndHoof", "Hoof Strike")] // a skill named by its id
    [InlineData("FugitiveDaggerBandits", "to the nearest 3 enemies within 4 metres")] // the range
    public async Task Snapshot_SkillTextsSayWhatTheGameDraws(string id, string expected)
    {
        string text = GameText.PlainText((await TestGame.LoadAsync()).FindSkill(id)!.Description)!;
        text.Should().Contain(expected).And.NotContain("Happiness Happiness").And.NotContain("Points Valour");
    }

    [Fact]
    public async Task Snapshot_EffectsAndOilsHaveTheirNumbersAndNames()
    {
        GameCatalog data = await TestGame.LoadAsync();
        data.Skills.SelectMany(s => s.Notes).Should().NotContain(n => n.Description.Contains("ATTR_") || n.Description.Contains("0%)"));
        data.Skills.Should().NotContain(s => s.Name.StartsWith("OilProc", StringComparison.Ordinal) && s.Name != s.Id, "only a skill without a name shows its id");
        data.FindSkill("BeltAccOilProcPoison")!.Name.Should().Be("Poisonous Oil I Concentrate");
    }

    [Theory]
    [InlineData("OilHemorraghe1", "Bleeding")] // the game lists it
    [InlineData("OilMomentumStrike", "Fury")] // only the text names it
    [InlineData("OilCharcoal", "Burning")]
    [InlineData("OilSwipping", "Poison", "Burning", "Bleeding")] // both do: said once
    [InlineData("OilStrengthProc1")] // an attribute is not a status
    public async Task Snapshot_OilsExplainTheStatusesTheyName(string id, params string[] expected)
    {
        IReadOnlyList<SkillNote> notes = (await TestGame.LoadAsync()).FindSkill(id)!.Notes;
        notes.Select(n => n.Name).Should().Equal(expected);
        notes.Should().OnlyContain(n => n.Icon != null && n.Description.Length > 0);
    }

    [Fact]
    public async Task Snapshot_RecipeItemsAreNamedAfterWhatTheyTeach()
    {
        GameCatalog data = await TestGame.LoadAsync();
        data.Find("RecipePlagueRemedy")!.Name.Should().Be("Recipe: Cure for the plague");
        data.Items.Where(i => i.Type == "Recipe").Should().NotContain(i => i.Name == i.Kind);
        data.Recipes.SelectMany(r => r.LearnCost).Select(c => data.Find(c.Item)!.Name).Where(n => n.StartsWith("Recipe", StringComparison.Ordinal))
            .Should().NotBeEmpty().And.OnlyContain(n => n.StartsWith("Recipe: ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Snapshot_TraitTextsKeepNoMarkerOrKnownToken()
    {
        GameCatalog data = await TestGame.LoadAsync();
        string[] leftovers = [.. data.Traits.Where(t => t.Description is not null && Regex.IsMatch(t.Description, @"\[[A-Za-z]+\]|::[^:\s]+::"))
            .Where(t => t.LevelVars is null).Select(t => t.Id)];
        leftovers.Should().BeEmpty();
        data.FindTrait("Camaraderie")!.Description.Should().Contain("Rage");
    }

    [Fact]
    public async Task Snapshot_Professions_AreTheTwelveJobTraits()
    {
        GameCatalog data = await TestGame.LoadAsync();
        data.Traits.Where(t => t.IsJob).Select(t => t.Id).Should().BeEquivalentTo(
            "Alchemist", "Bard", "Blacksmith", "Brewer", "Cook", "Fisherman", "Miner", "Scholar", "Thief", "Tinkerer", "Trapper", "Woodcutter");
    }

    [Fact]
    public async Task Snapshot_WarHorseTraits_HaveFourLevels_CountedFrom0()
    {
        GameCatalog data = await TestGame.LoadAsync();

        data.Traits.Where(t => t.FirstLevel == 0).Should().HaveCount(37).And.OnlyContain(t => t.MaxLevel == 3 && !t.IsJob);
        data.Traits.Where(t => t.HorseOnly).Should().HaveCount(38, "Twin has no levels");
        data.Traits.Where(t => t.FirstLevel == 0).Should().OnlyContain(t => t.HorseOnly);
        Trait charismatic = data.FindTrait("HorseCharismatic")!;
        charismatic.DescriptionAt(0).Should().Contain("5%");
        charismatic.DescriptionAt(3).Should().Contain("20%");
        data.FindTrait("Strong")!.MaxLevel.Should().Be(0);
        data.FindTrait("FormerIncompetent")!.MaxLevel.Should().Be(0, "it has a single level");
    }

    [Fact]
    public async Task Snapshot_PonySkills_AreLevelPicksWithPrerequisites()
    {
        GameCatalog data = await TestGame.LoadAsync();
        UnitClass pony = data.FindClass("Pony")!;
        pony.WeaponType.Should().BeNull();
        pony.Skills.Where(s => s.MinLevel is not null).Select(s => s.MinLevel).Distinct().Should().Equal(3, 5, 8, 12);
        pony.Requires["Tireless"].Should().Be("DraughtHorse");
        pony.Requires["Vigour"].Should().Be("WarHorse");
    }

    [Fact]
    public async Task Snapshot_SkillsWithAnUpgrade_HaveMaxLevel2()
    {
        GameCatalog data = await TestGame.LoadAsync();
        data.FindSkill("CrucialPrep")!.MaxLevel.Should().Be(2);
        data.FindSkill("TeamSpirit")!.MaxLevel.Should().Be(2);
        data.FindSkill("Crush")!.MaxLevel.Should().Be(1);
    }

    [Fact]
    public async Task Load_StillSucceeds_WhenTheEnglishTextsAreNotValidXml()
    {
        string game = Path.Combine(AppContext.BaseDirectory, "Fixtures", "game");
        string broken = Directory.CreateTempSubdirectory().FullName;
        try
        {
            TestPak.Write(
                Path.Combine(broken, "res.pak"),
                ("data.cdb", await File.ReadAllBytesAsync(Path.Combine(game, "data.cdb"))),
                ("lang/export_en.xml", "<export><sheet name=\"item\">"u8.ToArray()));
            GameCatalog data = (await TestGame.Loader(new FakeGame(broken)).LoadAsync())!;

            data.Items.Count.Should().BeGreaterThan(1000);
            data.FindClass("Pony").Should().NotBeNull();
            data.FindTrait("Camaraderie").Should().NotBeNull();
            data.HasLanguage("en").Should().BeFalse();
            data.LanguageProblem.Should().Contain("res.pak: XmlException").And.Contain("base/export_en.xml: missing");
        }
        finally
        {
            Directory.Delete(broken, true);
        }
    }

    private sealed class FakeGame(string? dir) : ISaveLocator
    {
        public string? FindGameDir() => dir;

        public GameInstall Install(string gameDir) => new(gameDir, GameStore.ChosenFolder, null);

        public IReadOnlyList<string> ListSaves(string gameDir) => [];
    }
}
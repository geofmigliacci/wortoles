using System.Text;
using System.Text.RegularExpressions;

using Wortoles.Format.Container;
using Wortoles.Format.Edits;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Tools;

namespace Wortoles.Infrastructure.Tests.Persistence;

public class SaveAnonymiserTests
{
    [Fact]
    public void Anonymise_PutsThePlaceholdersBack()
    {
        SaveFile clean = SaveAnonymiser.Anonymise(Fixtures.Read(Fixtures.ThreePlayers));
        SaveFile dirty = Dirty(clean);
        Encoding.UTF8.GetString(dirty.Body).Should().Contain(">Christopher</font>", "the game's log lines carry the names too");
        Encoding.UTF8.GetString(dirty.Body).Should().Contain("My campaign", "the game's state repeats the save name");

        SaveFile result = SaveAnonymiser.Anonymise(dirty);

        result.Header.Should().Equal(clean.Header);
        result.Body.Should().Equal(clean.Body);
    }

    [Fact]
    public void Anonymise_RenamesTheCharacters_AndNothingElse()
    {
        SaveDocument before = Fixtures.Open(Fixtures.ThreePlayers);
        SaveDocument after = Fixtures.Load(SaveAnonymiser.Anonymise(Fixtures.Read(Fixtures.ThreePlayers)));

        after.HasChanges.Should().BeFalse();
        after.Campaign.Units.Where(u => u.InParty).Should().OnlyContain(u => Regex.IsMatch(u.Name!, "^N[0-9]+$"));
        after.Campaign.Units.Select(u => (u.Uid, u.Kind, u.Level)).Should().Equal(before.Campaign.Units.Select(u => (u.Uid, u.Kind, u.Level)));
        string text = Encoding.UTF8.GetString(after.File.Body);
        before.Campaign.Units.Where(u => u.InParty).Should().OnlyContain(u => !Regex.IsMatch(text, $@"\b{Regex.Escape(u.Name!)}\b"));
    }

    /// <summary>N000013 is in the party. N000030 has left, and only the dialogs still name them.</summary>
    [Theory]
    [InlineData("N000013", "Gaspard")]
    [InlineData("N000030", "Mathieu")]
    public void Anonymise_RenamesACharacter_InTheDialogsToo(string placeholder, string name)
    {
        SaveFile save = Fixtures.Read(Fixtures.TwoPlayers2024);
        save.Body = Encoding.Latin1.GetBytes(Encoding.Latin1.GetString(save.Body).Replace(placeholder, name)); // as many letters, so nothing moves
        Encoding.UTF8.GetString(save.Body).Should().Contain($"Suggéré par {name}.");

        SaveFile result = SaveAnonymiser.Anonymise(save);

        Encoding.UTF8.GetString(result.Body).Should().NotContain(name);
    }

    [Fact]
    public void Anonymise_RefusesANameTooShortToReplace()
    {
        SaveFile save = Fixtures.Read(Fixtures.ThreePlayers);
        FieldSpan name = new ObjectWalker().Walk(save.Body, new HashSet<string> { "st.Unit" })
            .Objects.First(o => o.Class == "st.Unit" && o.Fields is not null && o.Get<float>("playerJoinedTime") > 0).Fields!["name"];
        EditPlan plan = new();
        plan.Set(name, EditPlan.WStr("X"));
        save.Body = plan.Apply(save.Body);

        Action act = () => SaveAnonymiser.Anonymise(save);

        act.Should().Throw<InvalidOperationException>().WithMessage("*too short*");
    }

    [Fact]
    public void Anonymise_DropsTheOlderSavesTheGameKeepsInside()
    {
        SaveFile clean = SaveAnonymiser.Anonymise(Fixtures.Read(Fixtures.ThreePlayers));
        FieldSpan backups = new ObjectWalker().Walk(clean.Body, new HashSet<string> { "st.GameState" })
            .Objects.Single(o => o.Class == "st.GameState" && o.Fields is not null).Fields!["backupData"];
        EditPlan plan = new();
        plan.Set(backups, EditPlan.WList([[1, .. EditPlan.WStr("WTA5")]])); // the first key, then the bytes of a save
        SaveFile dirty = Fixtures.Read(Fixtures.ThreePlayers);
        dirty.Body = plan.Apply(clean.Body);

        SaveAnonymiser.Anonymise(dirty).Body.Should().Equal(clean.Body);
    }

    [Fact]
    public void Anonymise_RefusesASaveThatStillHoldsAnother()
    {
        SaveFile save = Fixtures.Read(Fixtures.ThreePlayers);
        FieldSpan version = new ObjectWalker().Walk(save.Body, new HashSet<string> { "st.GameState" })
            .Objects.Single(o => o.Class == "st.GameState" && o.Fields is not null).Fields!["originalGameVersion"];
        EditPlan plan = new();
        plan.Add(new Splice(version.Start, version.End - version.Start, EditPlan.WStr("WTA5")));
        save.Body = plan.Apply(save.Body);

        Action act = () => SaveAnonymiser.Anonymise(save);

        act.Should().Throw<InvalidOperationException>().WithMessage("*another save*");
    }

    [Fact]
    public void Run_RefusesToOverwriteASave()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        byte[] before = File.ReadAllBytes(save.Path);

        Action act = () => SaveAnonymiser.Run(save.Path, save.Path);

        act.Should().Throw<IOException>();
        File.ReadAllBytes(save.Path).Should().Equal(before);
    }

    /// <summary>The fixture as it might come from a real game: the placeholders replaced by names and ids of other lengths.</summary>
    private static SaveFile Dirty(SaveFile clean)
    {
        return new IdentityRewriter(clean, new ObjectWalker()).Replace(
            new Dictionary<string, string> { ["S00000001"] = "S0a1b2c3d", ["S00000002"] = "S4e5f6a7b", ["S00000003"] = "S8c9d0e1f" },
            new Dictionary<string, string> { ["Player1"] = "Al", ["Player2"] = "Bérénice", ["Player3"] = "Christopher" },
            "My campaign",
            "The Old Guard");
    }
}
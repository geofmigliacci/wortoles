using System.Text;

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
        SaveFile clean = Fixtures.Read(Fixtures.ThreePlayers);
        SaveFile dirty = Dirty(clean);
        Encoding.UTF8.GetString(dirty.Body).Should().Contain(">Christopher</font>", "the game's log lines carry the names too");
        Encoding.UTF8.GetString(dirty.Body).Should().Contain("My campaign", "the game's state repeats the save name");

        SaveFile result = SaveAnonymiser.Anonymise(dirty);

        result.Header.Should().Equal(clean.Header);
        result.Body.Should().Equal(clean.Body);
    }

    [Fact]
    public void Anonymise_DropsTheOlderSavesTheGameKeepsInside()
    {
        SaveFile clean = Fixtures.Read(Fixtures.ThreePlayers);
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
        FieldSpan troop = new ObjectWalker().Walk(save.Body, new HashSet<string> { "st.GameState" })
            .Objects.Single(o => o.Class == "st.GameState" && o.Fields is not null).Fields!["troopName"];
        EditPlan plan = new();
        plan.Add(new Splice(troop.Start, troop.End - troop.Start, EditPlan.WStr("WTA5")));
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
            "My campaign");
    }
}
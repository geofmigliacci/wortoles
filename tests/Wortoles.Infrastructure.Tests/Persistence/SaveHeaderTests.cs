using Wortoles.Format.Haxe;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure.Tests.Persistence;

public class SaveHeaderTests
{
    private static readonly SaveSummaryReader Reader = new(new HaxeSerializer());

    [Fact]
    public void Parse_ReadsFieldsStringRefsAndCoop()
    {
        string text = "oy8:gameNamey12:It%C3%A9rer!y5:placey3:Abcy8:playTimed3600.5y7:irlTimed1700000000000y5:multioy4:namey1:xgy9:unitCounti7y4:timed10.5g";
        SaveSummary? s = Reader.Parse("x.dat", text);
        s.Should().NotBeNull();
        s.GameName.Should().Be("Itérer!");
        s.Place.Should().Be("Abc");
        s.PlayTime.Should().Be(TimeSpan.FromSeconds(3600.5));
        s.Coop.Should().BeTrue();
        s.UnitCount.Should().Be(7);
        Reader.Parse("x.dat", "oy8:gameNamey1:Ay5:multiny8:playTimed1g")!.Coop.Should().BeFalse("a null multi is a solo save");
    }

    [Fact]
    public void Read_RealSave_MatchesInGameInfo()
    {
        SaveSummary? s = Reader.Read(Fixtures.Path(Fixtures.ThreePlayers));
        s.Should().NotBeNull();
        s.GameName.Should().Be("Save");
        ((int)s.PlayTime.TotalHours).Should().Be(30);
        s.PlayTime.Minutes.Should().Be(27);
        s.Coop.Should().BeTrue();
        s.UnitCount.Should().Be(15);
        s.Backups.Should().Be(0);
        s.HasBackups.Should().BeFalse();
    }

    [Fact]
    public void Read_ReportsTheFileSize_AndCountsTheBackupsOfThatSaveOnly()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        string backups = Directory.CreateDirectory(Path.Combine(save.Dir, "backups")).FullName;
        string name = Path.GetFileName(save.Path);
        File.WriteAllBytes(Path.Combine(backups, $"{name}.20260101-101010.bak"), [1]);
        File.WriteAllBytes(Path.Combine(backups, $"{name}.20260102-101010.bak"), [1]);
        File.WriteAllBytes(Path.Combine(backups, "other.dat.20260101-101010.bak"), [1]);

        SaveSummary? s = Reader.Read(save.Path);

        s.Should().NotBeNull();
        s.Size.Should().Be(new FileInfo(save.Path).Length);
        s.Backups.Should().Be(2);
        s.HasBackups.Should().BeTrue();
    }
}
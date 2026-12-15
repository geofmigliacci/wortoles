using Wortoles.App.Services;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Tests.Services;

public class BackupChoiceTests
{
    private static SaveSummary Summary(TimeSpan played, int units) => new("s.sav", "Save", "Hamlet", null, played, new DateTime(2026, 12, 14, 17, 40, 0), false, null, units, 0);

    private static SaveBackup Backup => new("b.bak", new DateTime(2026, 12, 14, 18, 2, 0), 4300);

    [Fact]
    public void ABackupShowsWhatTheGameSavedInIt_AndHowItDiffersFromTheOpenSave()
    {
        SaveSummary open = Summary(TimeSpan.FromHours(12) + TimeSpan.FromMinutes(5), 9);
        SaveSummary older = Summary(TimeSpan.FromHours(10) + TimeSpan.FromMinutes(45), 7);

        BackupChoice row = BackupChoice.For(new BackupEntry(Backup, older, false), open);

        row.Title.Should().Be("Backed up 14-12-2026 18:02 · 4.2 KB");
        row.Detail.Should().Contain("Game saved 14-12-2026 17:40").And.Contain("10h45 played").And.Contain("Hamlet").And.Contain("7 units");
        row.Change.Should().Be("Compared to the open save: -1h20 played, -2 units");
    }

    [Fact]
    public void ABackupWithTheSameHeader_SaysNothingAboutChange_UnlessItIsTheOpenFile()
    {
        SaveSummary open = Summary(TimeSpan.FromHours(12), 9);

        BackupChoice.For(new BackupEntry(Backup, open, false), open).Change.Should().BeNull("the editor never rewrites the header");
        BackupChoice.For(new BackupEntry(Backup, open, true), open).Change.Should().Be("Same as the open save");
        BackupChoice.For(new BackupEntry(Backup, null, false), open).Detail.Should().Be("Header unreadable");
    }

    [Fact]
    public void TheOpenSaveIsNotABackup()
    {
        BackupChoice row = BackupChoice.Open(Summary(TimeSpan.FromHours(12), 9));

        row.Backup.Should().BeNull();
        row.Title.Should().Be("Open save now");
        row.Subtitle.Should().Contain("12h00 played");
    }
}
using Wortoles.App.Pages.Saves;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Tests.Pages.Saves;

public class SaveRowTests
{
    [Fact]
    public void Details_LeaveOutWhatTheSaveDoesNotSay()
    {
        SaveRow full = new(new SaveSummary(Path.Combine("saves", "a.dat"), "Save", "Alazar", "Tiltren", TimeSpan.FromHours(3), null, false, "Troop", 5, 0, 2048, 2));
        SaveRow bare = new(new SaveSummary(Path.Combine("saves", "b.dat"), "Save", null, null, TimeSpan.Zero, null, false, null, 1, 0, 100));

        full.Details.Should().Be("Troop · Alazar · Tiltren · 5 units");
        full.FileDetails.Should().Be("a.dat · 2 KB · 2 backups");
        bare.Details.Should().Be("1 unit");
        bare.FileDetails.Should().Be("b.dat · 100 B");
    }
}
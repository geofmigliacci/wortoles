using Wortoles.Infrastructure.Persistence;

namespace Wortoles.Infrastructure.Tests;

internal sealed partial class TempSave
{
    public SaveDocument Open() => Task.Run(() => Fixtures.Service().OpenAsync(Path)).GetAwaiter().GetResult();

    public void Save(SaveDocument doc) => Fixtures.Service().Save(Path, doc);
}
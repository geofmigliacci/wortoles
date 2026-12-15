using Wortoles.Domain;
using Wortoles.Domain.GameData;
using Wortoles.Format.Container;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure.Tests;

internal static partial class Fixtures
{
    /// <summary>The real save service on the real disk, as the app runs it.</summary>
    public static SaveService Service(IGameData? game = null) => new(new SaveContainer(), new ObjectWalker(), new FileSaveStore(), new FileSaveBackup(TimeProvider.System), game ?? TestGame.Files);

    /// <summary>A document over the committed file itself, for tests that never write it.</summary>
    public static SaveDocument Open(string name) => Load(Read(name));

    public static SaveDocument Load(SaveFile file) => new(file, new ObjectWalker(), TestGame.Data);

    /// <summary>Builds the document, writes and reads it back in memory.</summary>
    public static SaveDocument RoundTrip(SaveDocument doc)
    {
        SaveContainer container = new();
        return Load(container.Read(container.Write(doc.Build())));
    }

    public static WalkResult Walk(SaveFile file) => new ObjectWalker().Walk(file.Body, new HashSet<string> { "*" });
}
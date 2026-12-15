using Wortoles.Domain;
using Wortoles.Format.Container;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure.Persistence;

public sealed class SaveService(ISaveContainer container, IObjectWalker walker, ISaveStore store, ISaveBackup backup, IGameData game) : ISaveService
{
    public async Task<SaveDocument> OpenAsync(string path)
    {
        GameCatalog catalog = await game.LoadAsync()
            ?? throw new InvalidOperationException("Wartales was not found: the editor needs the installed game to read a save.");
        return new SaveDocument(container.Read(store.Read(path)), walker, catalog);
    }

    public IReadOnlyList<SaveBackup> Backups(string path) => backup.List(path);

    public void Restore(string path, SaveBackup from)
    {
        byte[] bytes = store.Read(from.Path);
        if (!container.Read(bytes).SignatureOk)
        {
            throw new InvalidDataException("The backup's signature is invalid; refusing to restore it.");
        }

        backup.Create(path, store.Read(path));
        store.WriteAtomic(path, bytes);
    }

    public void Save(string path, SaveDocument doc)
    {
        byte[] original = store.Read(path);
        if (!container.Read(original).SignatureOk)
        {
            throw new InvalidDataException("Original signature invalid; refusing to write.");
        }

        SaveFile built = doc.Build();
        byte[] bytes = container.Write(built);

        backup.Create(path, original);
        store.WriteAtomic(path, bytes);
        try
        {
            SaveFile back = container.Read(store.Read(path));
            if (!back.SignatureOk || !back.Body.AsSpan().SequenceEqual(built.Body))
            {
                throw new InvalidDataException("Written file failed verification.");
            }

            _ = walker.Walk(back.Body);
        }
        catch
        {
            store.Restore(path, original);
            throw;
        }
    }
}
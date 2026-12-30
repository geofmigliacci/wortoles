using Wortoles.Format.Container;
using Wortoles.Format.Hxbit;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure.Tests.Persistence;

public class SaveServiceTests
{
    [Fact]
    public async Task Save_BacksUpTheOriginal_BeforeItWrites()
    {
        (SaveService svc, MemoryStore store, MemoryBackup backup, byte[] original) = InMemory();
        SaveDocument doc = await svc.OpenAsync("save.dat");
        doc.Campaign.Wallet.Find("Gold")!.Count = 999;

        svc.Save("save.dat", doc);

        store.Log.Should().Equal("backup", "write");
        backup.Copies.Should().ContainSingle().Which.Should().Equal(original);
        store.Bytes.Should().NotEqual(original);
        (await svc.OpenAsync("save.dat")).Campaign.Wallet.Find("Gold")!.Count.Should().Be(999);
    }

    [Fact]
    public async Task Save_RestoresTheOriginal_WhenTheWrittenFileDoesNotVerify()
    {
        (SaveService svc, MemoryStore store, _, byte[] original) = InMemory(landWrites: false);
        SaveDocument doc = await svc.OpenAsync("save.dat");
        doc.Campaign.Wallet.Find("Gold")!.Count = 999;

        Action save = () => svc.Save("save.dat", doc);

        save.Should().Throw<InvalidDataException>().WithMessage("*failed verification*");
        store.Log.Should().Equal("backup", "write", "restore");
        store.Bytes.Should().Equal(original);
    }

    [Fact]
    public async Task Save_RefusesAnOriginalWithABadSignature_AndTouchesNothing()
    {
        (SaveService svc, _, _, byte[] original) = InMemory();
        SaveDocument doc = await svc.OpenAsync("save.dat");
        MemoryStore store = new(WithBadSignature(original));
        MemoryBackup backup = new(store);
        SaveService bad = new(new SaveContainer(), new ObjectWalker(), store, backup, TestGame.Files);

        Action save = () => bad.Save("save.dat", doc);

        save.Should().Throw<InvalidDataException>().WithMessage("*signature invalid*");
        backup.Copies.Should().BeEmpty();
        store.Log.Should().BeEmpty();
    }

    [Fact]
    public void FileSaveBackup_NamesTheCopyAfterTheProviderTime()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            new FileSaveBackup(new FixedTime(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero))).Create(Path.Combine(dir, "save000.dat"), [1, 2, 3]);

            string copy = Path.Combine(dir, "backups", "save000.dat.20260102-030405.bak");
            File.ReadAllBytes(copy).Should().Equal(1, 2, 3);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Restore_PutsABackupBack_AndKeepsTheFileItReplaced()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        byte[] original = File.ReadAllBytes(save.Path);
        SaveDocument doc = save.Open();
        doc.Campaign.Wallet.Find("Gold")!.Count = 999;
        save.Save(doc);
        byte[] edited = File.ReadAllBytes(save.Path);
        SaveService svc = Fixtures.Service();

        svc.Backups(save.Path).Should().ContainSingle().Which.Size.Should().Be(original.Length);
        svc.Restore(save.Path, svc.Backups(save.Path)[0]);

        File.ReadAllBytes(save.Path).Should().Equal(original);
        svc.Backups(save.Path).Should().HaveCount(2).And.Contain(b => b.Size == edited.Length);
        svc.Backups(save.Path).Select(b => File.ReadAllBytes(b.Path)).Should().ContainEquivalentOf(edited);
    }

    [Fact]
    public void Restore_RefusesABackupWithABadSignature_AndTouchesNothing()
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        byte[] original = File.ReadAllBytes(save.Path);
        byte[] tampered = WithBadSignature(original);
        string bad = Path.Combine(save.Dir, "bad.bak");
        File.WriteAllBytes(bad, tampered);

        Action restore = () => Fixtures.Service().Restore(save.Path, new SaveBackup(bad, DateTime.Now, tampered.Length));

        restore.Should().Throw<InvalidDataException>().WithMessage("*signature is invalid*");
        File.ReadAllBytes(save.Path).Should().Equal(original);
        Directory.Exists(Path.Combine(save.Dir, "backups")).Should().BeFalse();
    }

    [Fact]
    public void FileSaveBackup_ListsNewestFirst_AndNeverReplacesACopyMadeInTheSameSecond()
    {
        string dir = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string save = Path.Combine(dir, "save000.dat");
            FileSaveBackup first = new(new FixedTime(new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero)));
            first.Create(save, [1]);
            first.Create(save, [2]);
            new FileSaveBackup(new FixedTime(new DateTimeOffset(2026, 1, 3, 3, 4, 5, TimeSpan.Zero))).Create(save, [3, 3]);

            IReadOnlyList<SaveBackup> list = first.List(save);

            list.Should().HaveCount(3);
            list[0].Time.Should().Be(new DateTime(2026, 1, 3, 3, 4, 5));
            list[0].Size.Should().Be(2);
            list.Skip(1).Select(b => File.ReadAllBytes(b.Path)[0]).Should().Equal(2, 1); // the same second: the later written first
        }
        finally { Directory.Delete(dir, true); }
    }

    private static (SaveService Service, MemoryStore Store, MemoryBackup Backup, byte[] Original) InMemory(bool landWrites = true)
    {
        byte[] original = File.ReadAllBytes(Fixtures.Path(Fixtures.ThreePlayers));
        MemoryStore store = new(original) { LandWrites = landWrites };
        MemoryBackup backup = new(store);
        return (new SaveService(new SaveContainer(), new ObjectWalker(), store, backup, TestGame.Files), store, backup, original);
    }

    /// <summary>A copy that still reads as a save: only its signature is wrong.</summary>
    private static byte[] WithBadSignature(byte[] save)
    {
        byte[] bad = [.. save];
        int header = BitConverter.ToInt32(bad, 4); // "WTA5", then each section after its length: header, signature, body
        bad[4 + 4 + header + 4] ^= 0xFF;
        return bad;
    }

    /// <summary>A disk in memory that remembers what happened to it.</summary>
    private sealed class MemoryStore(byte[] initial) : ISaveStore
    {
        public byte[] Bytes { get; private set; } = initial;
        public bool LandWrites { get; init; } = true;
        public List<string> Log { get; } = [];

        public byte[] Read(string path) => Bytes;

        public void WriteAtomic(string path, byte[] bytes)
        {
            Log.Add("write");
            if (LandWrites)
            {
                Bytes = bytes;
            }
        }

        public void Restore(string path, byte[] original)
        {
            Log.Add("restore");
            Bytes = original;
        }
    }

    private sealed class MemoryBackup(MemoryStore store) : ISaveBackup
    {
        public List<byte[]> Copies { get; } = [];

        public void Create(string savePath, byte[] original)
        {
            store.Log.Add("backup");
            Copies.Add(original);
        }

        public IReadOnlyList<SaveBackup> List(string savePath) => [];
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override DateTimeOffset GetUtcNow() => now;
    }

    [Theory]
    [InlineData("cut in half")]
    [InlineData("junk at the end")]
    public async Task Open_RefusesADamagedSave_WithAMessage_AndLeavesTheFileAlone(string damage)
    {
        using TempSave save = new(Fixtures.ThreePlayers);
        SaveFile file = Fixtures.Read(Fixtures.ThreePlayers);
        file.Body = damage == "cut in half" ? file.Body[..(file.Body.Length / 2)] : [.. file.Body, 1, 2, 3];
        byte[] damaged = new SaveContainer().Write(file);
        File.WriteAllBytes(save.Path, damaged);

        Func<Task> open = () => Fixtures.Service().OpenAsync(save.Path);

        (await open.Should().ThrowAsync<InvalidDataException>()).Which.Message.Should().NotBeNullOrWhiteSpace();
        File.ReadAllBytes(save.Path).Should().Equal(damaged);
        Directory.Exists(Path.Combine(save.Dir, "backups")).Should().BeFalse();
    }
}
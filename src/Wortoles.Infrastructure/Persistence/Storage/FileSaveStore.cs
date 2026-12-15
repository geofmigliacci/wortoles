
namespace Wortoles.Infrastructure.Persistence.Storage;

public sealed class FileSaveStore : ISaveStore
{
    public byte[] Read(string path) => File.ReadAllBytes(path);

    public void WriteAtomic(string path, byte[] bytes)
    {
        string tmp = path + ".tmp";
        File.WriteAllBytes(tmp, bytes);
        File.Move(tmp, path, overwrite: true);
    }

    public void Restore(string path, byte[] original) => File.WriteAllBytes(path, original);
}
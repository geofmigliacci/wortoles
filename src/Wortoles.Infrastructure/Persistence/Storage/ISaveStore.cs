
namespace Wortoles.Infrastructure.Persistence.Storage;

/// <summary>Where save bytes come from and go to; a seam so <see cref="SaveService"/> can be tested without the disk.</summary>
public interface ISaveStore
{
    byte[] Read(string path);

    /// <summary>Writes through a temporary file, so the save is never left half written.</summary>
    void WriteAtomic(string path, byte[] bytes);

    /// <summary>Puts back the original bytes after a failed write.</summary>
    void Restore(string path, byte[] original);
}
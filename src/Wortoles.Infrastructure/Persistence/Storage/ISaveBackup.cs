
namespace Wortoles.Infrastructure.Persistence.Storage;

/// <summary>Keeps a copy of a save before it is overwritten.</summary>
public interface ISaveBackup
{
    void Create(string savePath, byte[] original);

    /// <summary>The copies made of <paramref name="savePath"/>, newest first.</summary>
    IReadOnlyList<SaveBackup> List(string savePath);
}
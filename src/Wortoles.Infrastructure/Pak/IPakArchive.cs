namespace Wortoles.Infrastructure.Pak;

public interface IPakArchive
{
    IReadOnlyCollection<string> Files { get; }
    bool Contains(string name);
    byte[] Read(string name);
}
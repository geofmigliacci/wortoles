namespace Wortoles.Infrastructure.Persistence.Storage;

public interface ISaveLocator
{
    string? FindGameDir();
    IReadOnlyList<string> ListSaves(string gameDir);
}
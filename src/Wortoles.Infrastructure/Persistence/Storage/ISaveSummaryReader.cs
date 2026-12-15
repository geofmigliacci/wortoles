namespace Wortoles.Infrastructure.Persistence.Storage;

public interface ISaveSummaryReader
{
    /// <summary>Returns null when the file is not a readable WTA5 save.</summary>
    SaveSummary? Read(string path);
}
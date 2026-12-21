namespace Wortoles.Infrastructure.GameData;

public interface IInstalledGameService
{
    /// <summary>What is known of the installed game now; null when Wartales is not found.</summary>
    InstalledGame? Find();
}
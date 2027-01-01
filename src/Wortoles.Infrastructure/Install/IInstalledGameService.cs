namespace Wortoles.Infrastructure.Install;

public interface IInstalledGameService
{
    /// <summary>What is known of the installed game now; null when Wartales is not found.</summary>
    InstalledGame? Find();
}
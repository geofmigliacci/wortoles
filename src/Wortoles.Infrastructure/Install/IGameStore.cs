namespace Wortoles.Infrastructure.Install;

/// <summary>A shop that installs games on this computer and keeps a record of where.</summary>
internal interface IGameStore
{
    /// <summary>Where Wartales may be. Folders that do not hold it, or no longer exist, are fine: the caller checks them.</summary>
    IEnumerable<GameInstall> Find();
}
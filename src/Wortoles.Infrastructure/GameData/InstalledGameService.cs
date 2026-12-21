using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Stores;

namespace Wortoles.Infrastructure.GameData;

/// <summary>Puts together what the stores and the game's own files say of the install.</summary>
public sealed class InstalledGameService(ISaveLocator locator, IGameVersionReader versions) : IInstalledGameService
{
    public InstalledGame? Find()
    {
        if (locator.FindGameDir() is not { } dir)
        {
            return null;
        }

        GameInstall install = locator.Install(dir);
        return new(versions.Read(dir), install.Store, install.Version);
    }
}
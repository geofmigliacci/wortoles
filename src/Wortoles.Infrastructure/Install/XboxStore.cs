using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Wortoles.Infrastructure.Install;

/// <summary>
/// The Xbox app and Game Pass: <c>.GamingRoot</c>, at the root of a drive, names the folders that hold its games (<c>XboxGames</c> by default).
/// Each game is in a <c>Content</c> folder, next to an <c>appxmanifest.xml</c> with its version.
/// </summary>
internal sealed class XboxStore(Func<IEnumerable<string>> drives) : IGameStore
{
    /// <summary>What comes before the folder names: "RGBX", then how many there are.</summary>
    private const int HeaderLength = 8;

    public XboxStore() : this(FixedDrives)
    {
    }

    public IEnumerable<GameInstall> Find() => drives().SelectMany(GameFolders)
        .Where(Directory.Exists)
        .SelectMany(Directory.GetDirectories)
        .Select(game => Path.Combine(game, "Content"))
        .Select(content => new GameInstall(content, GameStore.Xbox, Version(content)));

    private static IEnumerable<string> GameFolders(string drive)
    {
        string file = Path.Combine(drive, ".GamingRoot");
        if (!File.Exists(file))
        {
            return [];
        }

        byte[] bytes = File.ReadAllBytes(file);
        return bytes.AsSpan().StartsWith("RGBX"u8) && bytes.Length > HeaderLength
            ? Encoding.Unicode.GetString(bytes, HeaderLength, bytes.Length - HeaderLength).Split('\0', StringSplitOptions.RemoveEmptyEntries).Select(name => Path.Combine(drive, name))
            : [];
    }

    private static string? Version(string content)
    {
        string manifest = Path.Combine(content, "appxmanifest.xml");
        try
        {
            return File.Exists(manifest) ? XDocument.Load(manifest).Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "Identity")?.Attribute("Version")?.Value : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or XmlException)
        {
            return null;
        }
    }

    private static IEnumerable<string> FixedDrives() => DriveInfo.GetDrives().Where(d => d is { DriveType: DriveType.Fixed, IsReady: true }).Select(d => d.RootDirectory.FullName);
}
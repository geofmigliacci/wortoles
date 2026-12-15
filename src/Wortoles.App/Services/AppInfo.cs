using System.Reflection;
using System.Runtime.InteropServices;

namespace Wortoles.App.Services;

/// <summary>What the editor knows about itself, for the footer and the diagnostics.</summary>
public static class AppInfo
{
    /// <summary>The version of the app ("0.1.0"), without the commit the SDK appends.</summary>
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown";

    /// <summary>The versions a bug report needs: no save name or path.</summary>
    public static string Diagnostics(string? gameBuild) =>
        $"Wortoles {Version}\nWartales build {gameBuild ?? "not found"}\n{RuntimeInformation.OSDescription}\n.NET {Environment.Version}";
}
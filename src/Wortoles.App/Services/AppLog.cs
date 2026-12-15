using Serilog;
using Serilog.Core;

namespace Wortoles.App.Services;

/// <summary>Where the app writes what went wrong: plain text files, one a day, for a bug report.</summary>
public static class AppLog
{
    public static string Folder { get; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wortoles", "logs");

    public static Logger Create() => new LoggerConfiguration()
        .WriteTo.File(
            Path.Combine(Folder, "wortoles-.log"),
            rollingInterval: RollingInterval.Day,
            retainedFileCountLimit: 7,
            fileSizeLimitBytes: 8 * 1024 * 1024)
        .CreateLogger();
}
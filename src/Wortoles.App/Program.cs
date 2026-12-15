using System.Diagnostics;
using System.Runtime.InteropServices;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

using Serilog;

using Wortoles.App.Services;
using Wortoles.App.Shell;

namespace Wortoles.App;

sealed class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // The static Log is for startup and crashes, where there is no DI container; classes take ILogger<T>.
        Log.Logger = AppLog.Create();

        // While debugging, the debugger stops on the exception itself.
        if (!Debugger.IsAttached)
        {
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        }

        TaskScheduler.UnobservedTaskException += TaskScheduler_UnobservedTaskException;

        Log.Information("Wortoles {Version}, {Os}, .NET {Runtime}", AppInfo.Version, RuntimeInformation.OSDescription, Environment.Version);
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        Log.CloseAndFlush();
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();

    /// <summary>The app is about to close. UI thread errors do not get here: <see cref="App"/> handles them.</summary>
    private static void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        Exception? exception = e.ExceptionObject as Exception;
        Log.Fatal(exception, "Unhandled exception");

        try
        {
            // A window can only be made on the UI thread; this runs it right away when already there.
            Dispatcher.UIThread.Invoke(() => ShowCrashWindow(exception));
        }
        catch (Exception failed)
        {
            Log.Error(failed, "Could not show the crash window");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }

    /// <summary>The app's own loop has ended or cannot be trusted, so the window runs one until it is closed.</summary>
    private static void ShowCrashWindow(Exception? exception)
    {
        using CancellationTokenSource closed = new();
        CrashWindow window = new(exception);
        window.Closed += (_, _) => closed.Cancel();

        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime { MainWindow: { IsVisible: true } owner })
        {
            _ = window.ShowDialog(owner);
        }
        else
        {
            window.Show();
        }

        Dispatcher.UIThread.MainLoop(closed.Token);
    }

    private static void TaskScheduler_UnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception");
        e.SetObserved();
    }
}
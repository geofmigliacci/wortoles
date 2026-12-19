using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

using Microsoft.Extensions.DependencyInjection;

using Wortoles.App.Controls;
using Wortoles.App.Shell;

namespace Wortoles.App;

public partial class App : Application
{
    public override void Initialize()
    {
        SettingsRowRelease.Register();
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        ServiceProvider services = new ServiceCollection()
            .AddWortolesApp()
            .BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainWindow window = services.GetRequiredService<MainWindow>();
            desktop.MainWindow = window;
            KeepRunningOnErrors(window);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>An unexpected error on the UI thread does not close the app by itself: the user chooses, so unsaved edits are not lost with it.</summary>
    private static void KeepRunningOnErrors(MainWindow window)
    {
        MainViewModel vm = (MainViewModel)window.DataContext!;
        Dispatcher.UIThread.UnhandledException += async (_, e) =>
        {
            e.Handled = true;
            if (await vm.ReportUnexpectedAsync(e.Exception))
            {
                window.CloseWithoutSaving();
            }
        };
    }
}
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Threading;

using FluentAvalonia.UI.Controls;
using FluentAvalonia.UI.Windowing;

namespace Wortoles.App.Shell;

public partial class MainWindow : FAAppWindow
{
    /// <summary>Whether both bound values are the same page: shows the current one of the pages kept alive.</summary>
    public static readonly IMultiValueConverter Same = new FuncMultiValueConverter<object?, bool>(values => values.Distinct().Count() == 1);

    private bool closeConfirmed;

    /// <summary>Required by the XAML runtime loader / previewer; the app resolves the DI constructor.</summary>
    public MainWindow() => InitializeComponent();

    public MainWindow(MainViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        TitleBar.ExtendsContentIntoTitleBar = true;
        TitleBar.Height = 48;

        // Wartales can be started or closed at any time; ask every few seconds so the warning follows it.
        DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(3) };
        timer.Tick += (_, _) => vm.CheckGame();
        timer.Start();
    }

    /// <summary>Closes without asking about unsaved edits.</summary>
    public void CloseWithoutSaving()
    {
        closeConfirmed = true;
        Close();
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (closeConfirmed || DataContext is not MainViewModel vm)
        {
            return;
        }

        e.Cancel = true;
        if (await vm.CanLeaveAsync())
        {
            CloseWithoutSaving();
        }
    }

    private void Navigation_BackRequested(object? sender, FANavigationViewBackRequestedEventArgs e) => (DataContext as MainViewModel)?.CloseCommand.Execute(null);
}
using Avalonia.Controls;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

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
        timer.Tick += (_, _) => vm.Editor.CheckGame();
        timer.Start();
    }

    /// <summary>Closes without asking about unsaved edits.</summary>
    public void CloseWithoutSaving()
    {
        closeConfirmed = true;
        Close();
    }

    /// <summary>Ctrl+1 to Ctrl+4 show a page, Ctrl+F goes to its search box; not behind an open dialog.</summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.Control || DataContext is not MainViewModel { Editor: { IsLoaded: true, IsBusy: false } } vm
            || this.GetVisualDescendants().OfType<FAContentDialog>().Any())
        {
            return;
        }

        int page = e.Key - Key.D1;
        if (page >= 0 && page < vm.Pages.Count)
        {
            vm.PageIndex = page;
            e.Handled = true;
        }
        else if (e.Key == Key.F && Menu.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.Name == "SearchBox" && t.IsEffectivelyVisible) is { } search)
        {
            search.Focus();
            search.SelectAll();
            e.Handled = true;
        }
    }

    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (closeConfirmed || DataContext is not MainViewModel vm)
        {
            return;
        }

        e.Cancel = true;
        if (await vm.Editor.CanLeaveAsync())
        {
            CloseWithoutSaving();
        }
    }
}
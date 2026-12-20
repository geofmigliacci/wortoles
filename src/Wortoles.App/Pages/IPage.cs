using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Pages;

/// <summary>A page of the editor, shown as a tab. Its view is found from its type (see the templates in MainWindow).</summary>
public interface IPage
{
    /// <summary>The tab's header.</summary>
    string Title { get; }

    /// <summary>Shown before the title.</summary>
    FASymbol Icon { get; }
}
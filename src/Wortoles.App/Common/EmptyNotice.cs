using System.Windows.Input;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Common;

/// <summary>Why a page or a list has nothing to show, and the button that gets out of it. Shown by <see cref="EmptyNoticeView"/> on a page and <see cref="EmptySearchView"/> in a dialog.</summary>
public sealed record EmptyNotice(FASymbol Icon, string Title, string Message, string Action, ICommand Command);
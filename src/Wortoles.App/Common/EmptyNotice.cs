using System.Windows.Input;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Common;

/// <summary>Why a page or a list has nothing to show, and the button that gets out of it, if any. Shown by <see cref="EmptyNoticeView"/>.</summary>
public sealed record EmptyNotice(FASymbol Icon, string Title, string Message, string? Action = null, ICommand? Command = null);
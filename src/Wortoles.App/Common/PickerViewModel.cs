using System.Collections;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FluentAvalonia.UI.Controls;

namespace Wortoles.App.Common;

/// <summary>A dialog that searches a list and picks one entry. The entry type decides what the list shows.</summary>
public abstract partial class PickerViewModel<T> : ObservableObject, IPickerViewModel where T : class
{
    private string search = string.Empty;
    private T? selected;

    /// <summary>The entries that match <see cref="Search"/>.</summary>
    public abstract IEnumerable<T> Results { get; }

    public string Search
    {
        get => search;
        set
        {
            if (SetProperty(ref search, value))
            {
                OnSearchChanged();
                OnPropertyChanged(nameof(Notice));
                OnPropertyChanged(nameof(AsksToSelect));
            }
        }
    }

    public T? Selected
    {
        get => selected;
        set
        {
            if (SetProperty(ref selected, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                OnPropertyChanged(nameof(AsksToSelect));
                OnPropertyChanged(nameof(Description));
                OnSelectedChanged();
            }
        }
    }

    IEnumerable IPickerViewModel.Results => Results;

    object? IPickerViewModel.Selected
    {
        get => Selected;
        set => Selected = (T?)value;
    }

    public bool HasSelection => Selected is not null;

    /// <summary>Whether the dialog can be confirmed.</summary>
    public virtual bool CanAdd => HasSelection;

    /// <summary>Says that the search matches no entry; null when it does, or when there is no search.</summary>
    public EmptyNotice? Notice => Search.Trim() is { Length: > 0 } text && !Results.Any()
        ? new(FASymbol.Find, $"No result for \"{text}\"", SearchHint, "Clear search", ClearSearchCommand)
        : null;

    /// <summary>Whether to say that an entry can be selected: none is, and the list has some.</summary>
    public bool AsksToSelect => !HasSelection && Notice is null;

    /// <summary>What the selected entry is or does; shown under the list. Null when there is nothing to say.</summary>
    public virtual string? Description => null;

    /// <summary>What else to search for when nothing matches.</summary>
    protected virtual string SearchHint => "Try another name.";

    protected abstract void OnSearchChanged();

    protected virtual void OnSelectedChanged()
    {
    }

    [RelayCommand]
    private void ClearSearch() => Search = string.Empty;
}
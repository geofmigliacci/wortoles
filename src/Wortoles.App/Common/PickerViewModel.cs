using System.Collections;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Wortoles.App.Common;

/// <summary>A dialog that searches a list and picks one entry. The entry type decides what the list shows.</summary>
public abstract class PickerViewModel<T> : ObservableObject, IPickerViewModel where T : class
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
                OnPropertyChanged(nameof(Description));
                OnPropertyChanged(nameof(Stats));
                OnPropertyChanged(nameof(HasStats));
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

    /// <summary>What the selected entry is or does; shown under the list. Null when there is nothing to say.</summary>
    public virtual string? Description => null;

    /// <summary>One line per stat of the selected entry; empty when it has none.</summary>
    public virtual IReadOnlyList<string> Stats => [];

    public bool HasStats => Stats.Count > 0;

    protected abstract void OnSearchChanged();

    protected virtual void OnSelectedChanged()
    {
    }
}
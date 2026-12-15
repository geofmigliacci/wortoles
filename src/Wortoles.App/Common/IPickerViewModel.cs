using System.Collections;
using System.ComponentModel;

namespace Wortoles.App.Common;

/// <summary>What <see cref="SearchPickerView"/> binds to: a <see cref="PickerViewModel{T}"/> whatever its entry type, so the bindings can be compiled.</summary>
public interface IPickerViewModel : INotifyPropertyChanged
{
    string Search { get; set; }

    IEnumerable Results { get; }

    object? Selected { get; set; }

    bool HasSelection { get; }

    string? Description { get; }

    IReadOnlyList<string> Stats { get; }

    bool HasStats { get; }
}
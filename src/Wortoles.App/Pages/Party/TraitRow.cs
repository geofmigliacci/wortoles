using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>A trait of a unit, shown and edited in the character sheet.</summary>
public sealed partial class TraitRow : ObservableObject
{
    private readonly Action<TraitRow> remove;
    private readonly Action edited;

    public TraitRow(UnitTrait trait, Action<TraitRow> remove, Action edited)
    {
        Trait = trait;
        this.remove = remove;
        this.edited = edited;
    }

    public UnitTrait Trait { get; }
    public string Kind => Trait.Kind;
    public string Name => Trait.Name;
    public int MaxLevel => Trait.MaxLevel;
    public string? Description => Trait.Description;

    public bool HasLevel => MaxLevel > 0;
    public bool HasDescription => !string.IsNullOrEmpty(Description);

    public int Level
    {
        get => Trait.Level;
        set
        {
            int wanted = Math.Clamp(value, 0, 20);
            if (wanted == Trait.Level)
            {
                return;
            }

            Trait.Level = wanted;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Description));
            edited();
        }
    }

    public int Xp
    {
        get => Trait.Xp;
        set
        {
            int wanted = Math.Clamp(value, 0, 1_000_000);
            if (wanted == Trait.Xp)
            {
                return;
            }

            Trait.Xp = wanted;
            OnPropertyChanged();
            edited();
        }
    }

    [RelayCommand]
    private void Remove() => remove(this);
}
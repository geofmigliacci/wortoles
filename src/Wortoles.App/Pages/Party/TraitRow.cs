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
    public int MinLevel => Shown(0);
    public int MaxLevel => Shown(Trait.MaxLevel);
    public string? Description => Trait.Description;

    public bool HasLevel => Trait.MaxLevel > 0;

    /// <summary>A war horse's trait has levels but gains no xp.</summary>
    public bool HasXp => HasLevel && Trait.FirstLevel > 0;

    public bool HasDescription => !string.IsNullOrEmpty(Description);

    /// <summary>The level the game shows, in stars for a war horse's trait: the first is 1, also where the save counts from 0.</summary>
    public int Level
    {
        get => Shown(Trait.Level);
        set
        {
            int wanted = Math.Clamp(value, MinLevel, HasLevel ? MaxLevel : 20) - Shown(0);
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

    private int Shown(int level) => level - Trait.FirstLevel + 1;

    [RelayCommand]
    private void Remove() => remove(this);
}
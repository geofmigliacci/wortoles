using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>The traits and the professions of a unit, edited in its Fighter tab.</summary>
public sealed partial class UnitTraitsSheet : ObservableObject
{
    private readonly Unit unit;
    private readonly IDialogService dialogs;
    private readonly Action edited;
    private readonly Action removed;

    /// <summary>Why the last change was refused; null when it was made.</summary>
    [ObservableProperty] private string? message;

    /// <param name="unit">Whose traits.</param>
    /// <param name="traits">Every trait of the game; the sheet offers those that suit the unit.</param>
    /// <param name="dialogs">Asks which one to add.</param>
    /// <param name="edited">Called after every edit.</param>
    /// <param name="removed">Called before <paramref name="edited"/> when a trait was removed: lycanthropy goes with its own.</param>
    public UnitTraitsSheet(Unit unit, IReadOnlyCollection<Trait> traits, IDialogService dialogs, Action edited, Action removed)
    {
        this.unit = unit;
        this.dialogs = dialogs;
        this.edited = edited;
        this.removed = removed;
        Choices = [.. traits.Where(t => !t.IsJob && unit.Traits.Suits(t)).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
        JobChoices = [.. traits.Where(t => t.IsJob).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
        Refresh();
    }

    /// <summary>The traits, without the current profession.</summary>
    public ObservableCollection<TraitRow> Rows { get; } = [];
    public IReadOnlyList<Trait> Choices { get; }
    public bool HasChoices => Choices.Count > 0;
    public ObservableCollection<JobRow> Jobs { get; } = [];
    public IReadOnlyList<Trait> JobChoices { get; }
    public bool HasJobChoices => JobChoices.Count > 0;

    /// <summary>A fighter whose save keeps professions; an animal only shows one it already has.</summary>
    public bool HasJobs => unit.Traits.CanHaveJobs && (unit.Traits.Jobs.Count > 0 || unit.Skills is not null);

    public string JobText => unit.Traits.Job is { } job ? $"Current: {job.Name}" : "No profession.";
    public string JobButton => unit.Traits.Job is null ? "Give profession" : "Change profession";

    /// <summary>Shows what the unit holds now. The current profession is one of the traits; it is edited with the others, under Professions.</summary>
    public void Refresh()
    {
        Rows.Clear();
        foreach (UnitTrait trait in unit.Traits.Where(t => t != unit.Traits.Job))
        {
            Rows.Add(Row(trait));
        }

        Jobs.Clear();
        foreach (UnitJob job in unit.Traits.Jobs.OrderByDescending(j => j.IsCurrent))
        {
            Jobs.Add(new JobRow(job, job.IsCurrent ? unit.Traits.Job : null, edited));
        }
    }

    [RelayCommand]
    private async Task AddAsync()
    {
        if (await dialogs.PickTraitAsync(new AddTraitViewModel(Choices)) is not { } def)
        {
            return;
        }

        Message = unit.Traits.WhyNotAdd(def);
        if (Message is not null)
        {
            return;
        }

        try
        {
            Rows.Add(Row(unit.Traits.Add(def.Id)));
            edited();
        }
        catch (NotSupportedException e)
        {
            Message = e.Message;
        }
    }

    [RelayCommand]
    private async Task ChangeJobAsync()
    {
        if (await dialogs.PickTraitAsync(new AddTraitViewModel(JobChoices) { Title = JobButton }) is not { } def)
        {
            return;
        }

        try
        {
            unit.Traits.SetJob(def.Id);
        }
        catch (NotSupportedException e)
        {
            Message = e.Message;
            return;
        }

        Message = null;
        Refresh();
        OnPropertyChanged(nameof(JobText));
        OnPropertyChanged(nameof(JobButton));
        edited();
    }

    private TraitRow Row(UnitTrait trait) => new(trait, Remove, edited);

    private void Remove(TraitRow row)
    {
        try
        {
            unit.Traits.Remove(row.Trait);
        }
        catch (NotSupportedException e)
        {
            Message = e.Message;
            return;
        }

        Message = null;
        _ = Rows.Remove(row);
        removed();
        edited();
    }
}
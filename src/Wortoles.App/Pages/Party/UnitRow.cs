using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

using Avalonia.Media;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Wortoles.App.Services;
using Wortoles.Domain.GameData;
using Wortoles.Domain.Units;

namespace Wortoles.App.Pages.Party;

/// <summary>One unit's character sheet. Every change goes straight to <see cref="Unit"/>.</summary>
public partial class UnitRow : ObservableObject
{
    /// <summary>The attributes a player can raise, in the order the game lists them.</summary>
    private static readonly (string Key, string Name)[] AttributeKeys =
    [
        ("Strength", "Strength"), ("Dexterity", "Dexterity"), ("Constitution", "Constitution"),
        ("Willpower", "Willpower"), ("CritHitPercent", "Critical hit (%)"), ("Movement", "Movement"),
    ];

    private readonly IItemIconProvider? icons;
    private readonly IDialogService dialogs;
    private readonly Action<string> report;
    private UnitLook? drawnLook;
    [ObservableProperty] private string xpText = string.Empty;
    [ObservableProperty] private double xpPercent;
    [ObservableProperty] private string? traitMessage;

    public UnitRow(Unit unit, IReadOnlyCollection<Trait> traits, IItemIconProvider? icons, IDialogService dialogs, Action<string> report)
    {
        Unit = unit;
        this.icons = icons;
        this.dialogs = dialogs;
        this.report = report;
        TraitChoices = [.. traits.Where(t => !t.IsJob && unit.Traits.Suits(t)).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
        JobChoices = [.. traits.Where(t => t.IsJob).OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)];
        LoadTraitsAndJobs();

        if (unit.Skills is { } tree)
        {
            Skills = new UnitSkills(unit, tree, icons, Try, Specialized);
            Skills.SetUnitLevel(Level);
        }

        Cavalier = CavalierSkills.Create(unit, icons, Try);
        Lycanthropy = LycanthropySheet.Create(unit, icons, Try, LycanthropyChanged);

        Appearance = AppearanceSheet.Create(unit, icons, Try);
        Appearance?.PropertyChanged += (_, _) => _ = DrawHeadAsync();

        LoadAttributes();
        UpdateXpText();
    }

    /// <summary>Raised after the unit was changed.</summary>
    public event Action? Edited;

    public Unit Unit { get; }

    public string Display => Unit.Name ?? Unit.Kind ?? string.Empty;

    /// <summary>Whether the game lets a player rename the unit.</summary>
    public bool CanRename => Unit.Stored.HasFlag(UnitField.Name);

    /// <summary>The class as the game names it (Scorpion), or its id when the game data does not know it.</summary>
    public string ClassName => Unit.ClassName;

    /// <summary>The picture of the unit's specialization; null when it has none.</summary>
    public IImage? Emblem => Skills?.CurrentSpec?.Icon;

    /// <summary>What the list of fighters shows: the unit's head once it is drawn, or the class of a unit without a look to draw (a bear).</summary>
    public IImage? ListPicture => Appearance is null ? ClassIcon : Head?.Picture;

    /// <summary>The last head drawn, with the look it shows; null until the first one is.</summary>
    public (UnitLook Look, IImage? Picture)? Head { get; private set; }

    /// <summary>The class beside its name in the list; null for a horse, whose head says it, and for a unit whose picture it already is.</summary>
    public IImage? ListClassIcon => Appearance is FighterAppearance ? ClassIcon : null;

    /// <summary>The game's horse's head for a rider; null for the others.</summary>
    public IImage? RiderMark => HasCavalier ? icons?.RiderMark : null;

    /// <summary>The game's wolf's head for a lycanthrope; null for the others.</summary>
    public IImage? LycanthropeMark => Lycanthropy?.IsInfected == true ? icons?.LycanthropeMark : null;

    /// <summary>The picture behind the unit's name; null without the game.</summary>
    public IImage? Scenery => icons?.GetScene(FighterScene.Of(Unit));

    public bool InParty => Unit.InParty;

    public int Level
    {
        get => Unit.Level;
        set
        {
            Change(Unit.Level, Math.Clamp(value, 1, Unit.MaxLevel), v => Unit.Level = v);
            Skills?.SetUnitLevel(Level);
            OnPropertyChanged(nameof(PaidSalaryText));
            UpdateXpText();
        }
    }

    public int Points
    {
        get => Unit.AptitudePoints;
        set => Change(Unit.AptitudePoints, Math.Clamp(value, 0, Unit.MaxAptitudePoints), v => Unit.AptitudePoints = v);
    }

    public int Xp
    {
        get => Unit.Xp;
        set
        {
            Change(Unit.Xp, Math.Clamp(value, 0, Unit.MaxXp), v => Unit.Xp = v);
            UpdateXpText();
        }
    }

    public int Salary
    {
        get => Unit.Salary;
        set
        {
            Change(Unit.Salary, Math.Clamp(value, 0, Unit.MaxSalary), v => Unit.Salary = v);
            OnPropertyChanged(nameof(PaidSalaryText));
        }
    }

    public string PaidSalaryText => Unit.PaidSalary == 0 ? "Unpaid" : $"{Unit.PaidSalary} in game";

    public bool HasSalary => Unit.Stored.HasFlag(UnitField.Salary);

    /// <summary>The game's gold coin, shown by the wage.</summary>
    public IImage? GoldIcon { get; init; }

    public int MaxLevel { get; } = Unit.MaxLevel;
    public IReadOnlyList<Trait> TraitChoices { get; }
    public ObservableCollection<AttributeRow> Attributes { get; } = [];
    public ObservableCollection<TraitRow> Traits { get; } = [];
    public ObservableCollection<JobRow> Jobs { get; } = [];
    public IReadOnlyList<Trait> JobChoices { get; }
    public UnitSkills? Skills { get; }
    public CavalierSkills? Cavalier { get; }

    /// <summary>Null for a unit that cannot be a lycanthrope (an animal).</summary>
    public LycanthropySheet? Lycanthropy { get; }

    /// <summary>Null for a unit whose look cannot be edited (a bear).</summary>
    public AppearanceSheet? Appearance { get; }

    public bool HasAttributes => Attributes.Count > 0;
    public bool HasTraitChoices => TraitChoices.Count > 0;
    public bool HasJobChoices => JobChoices.Count > 0;

    /// <summary>A fighter whose save keeps professions; an animal only shows one it already has.</summary>
    public bool HasJobs => Unit.Traits.CanHaveJobs && (Unit.Traits.Jobs.Count > 0 || Unit.Skills is not null);

    public string JobText => Unit.Traits.Job is { } job ? $"Current: {job.Name}" : "No profession.";
    public string JobButton => Unit.Traits.Job is null ? "Give profession" : "Change profession";
    public bool HasSkills => Skills is not null;
    public bool HasCavalier => Cavalier is not null;

    private IImage? ClassIcon => icons?.GetIcon(Unit.ClassIcon);

    /// <summary>Draws the unit's head for the list, unless it is drawn as it looks now. A changed look draws it again.</summary>
    public async Task DrawHeadAsync()
    {
        if (icons is null || Appearance?.Look is not { } look || look == drawnLook)
        {
            return;
        }

        drawnLook = look;
        IImage? drawn = await icons.DrawHeadAsync(look);
        if (look == drawnLook) // else it changed meanwhile, and that one is on its way
        {
            Head = (look, drawn);
            OnPropertyChanged(nameof(ListPicture));
        }
    }

    /// <summary>Shows a head already drawn, if there is one of the unit's look: saving reads every unit again, and drawing them again would make the list flicker.</summary>
    public void TakeHead(IReadOnlyDictionary<UnitLook, IImage> drawn)
    {
        if (Appearance?.Look is { } look && drawn.TryGetValue(look, out IImage? picture))
        {
            drawnLook = look;
            Head = (look, picture);
        }
    }

    [RelayCommand]
    private async Task RenameAsync()
    {
        if (await dialogs.RenameFighterAsync(Display) is { } name && name != Unit.Name && Try(() => Unit.Rename(name)))
        {
            OnPropertyChanged(nameof(Display));
        }
    }

    [RelayCommand]
    private async Task AddTraitAsync()
    {
        if (await dialogs.PickTraitAsync(new AddTraitViewModel(TraitChoices)) is not { } def)
        {
            return;
        }

        TraitMessage = Unit.Traits.WhyNotAdd(def);
        if (TraitMessage is not null)
        {
            return;
        }

        try
        {
            Traits.Add(Row(Unit.Traits.Add(def.Id)));
            OnPropertyChanged(nameof(PaidSalaryText)); // Volunteer lowers the wage
            Edited?.Invoke();
        }
        catch (NotSupportedException e)
        {
            TraitMessage = e.Message;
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
            Unit.Traits.SetJob(def.Id);
        }
        catch (NotSupportedException e)
        {
            TraitMessage = e.Message;
            return;
        }

        TraitMessage = null;
        LoadTraitsAndJobs();
        OnPropertyChanged(nameof(JobText));
        OnPropertyChanged(nameof(JobButton));
        Edited?.Invoke();
    }

    /// <summary>The current profession is one of the traits; it is edited with the others, under Professions.</summary>
    private void LoadTraitsAndJobs()
    {
        Traits.Clear();
        foreach (UnitTrait trait in Unit.Traits.Where(t => t != Unit.Traits.Job))
        {
            Traits.Add(Row(trait));
        }

        Jobs.Clear();
        foreach (UnitJob job in Unit.Traits.Jobs.OrderByDescending(j => j.IsCurrent))
        {
            Jobs.Add(new JobRow(job, job.IsCurrent ? Unit.Traits.Job : null, () => Edited?.Invoke()));
        }
    }

    private TraitRow Row(UnitTrait trait) => new(trait, RemoveTrait, () => Edited?.Invoke());

    private void RemoveTrait(TraitRow row)
    {
        try
        {
            Unit.Traits.Remove(row.Trait);
        }
        catch (NotSupportedException e)
        {
            TraitMessage = e.Message;
            return;
        }

        TraitMessage = null;
        _ = Traits.Remove(row);
        OnPropertyChanged(nameof(PaidSalaryText));
        if (Lycanthropy is { } sheet)
        {
            sheet.Refresh(); // the lycanthropy goes with its trait
            Skills?.Improvements.Refresh();
            OnPropertyChanged(nameof(LycanthropeMark));
            OnPropertyChanged(nameof(Scenery));
        }

        Edited?.Invoke();
    }

    /// <summary>Lycanthropy comes with a trait, and a mutation is a skill that can have an improved version.</summary>
    private void LycanthropyChanged()
    {
        LoadTraitsAndJobs();
        Skills?.Improvements.Refresh();
        OnPropertyChanged(nameof(LycanthropeMark));
        OnPropertyChanged(nameof(Scenery));
    }

    /// <summary>A specialization is a class of its own: its name, picture and base attributes come with it.</summary>
    private void Specialized()
    {
        OnPropertyChanged(nameof(ClassName));
        OnPropertyChanged(nameof(Emblem));
        OnPropertyChanged(nameof(ListPicture));
        OnPropertyChanged(nameof(ListClassIcon));
        Attributes.Clear();
        LoadAttributes();
        OnPropertyChanged(nameof(HasAttributes));
    }

    private void LoadAttributes()
    {
        if (!Unit.Stored.HasFlag(UnitField.Upgrades) || Unit.BaseAttributes is not { } basis)
        {
            return;
        }

        foreach ((string key, string name) in AttributeKeys.Where(a => basis.ContainsKey(a.Key)))
        {
            AttributeRow row = new(key, name, basis[key], basis[key] + Unit.Upgrades.Where(u => u.Attribute == key).Sum(u => u.Value));
            row.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(AttributeRow.Total))
                {
                    int total = Math.Clamp(row.Total, row.Base - Unit.MaxBonus, row.Base + Unit.MaxBonus);
                    _ = Try(() => Unit.SetUpgrades(UnitRules.WithTotal([.. Unit.Upgrades], row.Key, row.Base, total)));
                }
            };
            Attributes.Add(row);
        }
    }

    /// <summary>Makes one edit of the unit; false, with the reason reported, when the save cannot take it.</summary>
    private bool Try(Action edit)
    {
        try
        {
            edit();
        }
        catch (NotSupportedException e)
        {
            report(e.Message);
            return false;
        }

        Edited?.Invoke();
        return true;
    }

    /// <summary>Applies a number typed by the user, then shows what the unit holds.</summary>
    private void Change(int current, int wanted, Action<int> set, [CallerMemberName] string? property = null)
    {
        if (wanted != current)
        {
            _ = Try(() => set(wanted));
        }

        OnPropertyChanged(property);
    }

    private void UpdateXpText()
    {
        XpText = Unit.XpToNext is { } need ? $"{Xp}/{need} XP to level {Level + 1}" : $"{Xp} XP (last level)";
        XpPercent = Unit.XpToNext is { } next and > 0 ? Math.Min(100, 100.0 * Xp / next) : 100;
    }
}
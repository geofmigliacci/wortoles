using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using Wortoles.App.Converters;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.App.Pages.Saves;

/// <summary>A save of the launcher's list; <see cref="IsOpening"/> while it is being read.</summary>
public partial class SaveRow(SaveSummary summary) : ObservableObject
{
    private static readonly FileSizeConverter Size = new();

    [ObservableProperty] private bool isOpening;

    public SaveSummary Summary { get; } = summary;
    public string Path => Summary.Path;

    /// <summary>"Troop · Place · Region · 5 units": what tells two campaigns apart, leaving out what the save does not say.</summary>
    public string Details => Join(Summary.TroopName, Summary.Place, Summary.Region, Summary.UnitCount == 1 ? "1 unit" : $"{Summary.UnitCount} units");

    /// <summary>"file.dat · 210.6 KB · 2 backups": the file itself, for the one who looks for it.</summary>
    public string FileDetails => Join(Summary.FileName, Size.Convert(Summary.Size, typeof(string), null, CultureInfo.CurrentCulture) as string, Summary.HasBackups ? $"{Summary.Backups} backups" : null);

    private static string Join(params string?[] parts) => string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
}
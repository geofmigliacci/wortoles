using System.Text.Json;

namespace Wortoles.Infrastructure.Settings;

/// <summary>Keeps the user's settings in a JSON file, <c>%LOCALAPPDATA%\Wortoles\settings.json</c>.</summary>
public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly string file;

    public SettingsService() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Wortoles", "settings.json"))
    {
    }

    /// <summary>Keeps the settings in the given file instead of the user's own.</summary>
    internal SettingsService(string file)
    {
        this.file = file;
        Current = Read(file);
    }

    public UserSettings Current { get; private set; }

    public void Save(UserSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(settings, Options));
        Current = settings;
    }

    /// <summary>A file that is missing or cannot be read gives the defaults: settings must never keep the editor from starting.</summary>
    private static UserSettings Read(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(file), Options) ?? new() : new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }
}
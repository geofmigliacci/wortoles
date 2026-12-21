namespace Wortoles.Infrastructure.Settings;

public interface ISettingsService
{
    /// <summary>The settings in use: the saved ones, or the defaults when there are none.</summary>
    UserSettings Current { get; }

    /// <summary>Writes the settings, which are then <see cref="Current"/>; throws, changing nothing, when they cannot be written.</summary>
    void Save(UserSettings settings);
}
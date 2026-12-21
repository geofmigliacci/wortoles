using Wortoles.Infrastructure.Settings;

namespace Wortoles.Infrastructure.Tests.Settings;

public sealed class SettingsServiceTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("wortoles-settings-").FullName;

    private string SettingsFile => Path.Combine(root, "Wortoles", "settings.json");

    public void Dispose()
    {
        Directory.Delete(root, true);
        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Save_IsReadBackInALaterRun()
    {
        UserSettings chosen = new() { GameFolder = @"D:\Games\Wartales" };
        SettingsService settings = new(SettingsFile);
        settings.Current.Should().Be(new UserSettings(), "there is no file yet");

        settings.Save(chosen);

        settings.Current.Should().Be(chosen);
        new SettingsService(SettingsFile).Current.Should().Be(chosen);
    }

    [Theory]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("{ \"gameFolder\": ")]
    [InlineData("{ \"gameFolder\": 3 }")]
    public void ABrokenFile_GivesTheDefaults_AndCanBeSavedOver(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, content);

        SettingsService settings = new(SettingsFile);
        settings.Current.Should().Be(new UserSettings());

        settings.Save(new UserSettings { GameFolder = "game" });
        new SettingsService(SettingsFile).Current.GameFolder.Should().Be("game");
    }
}
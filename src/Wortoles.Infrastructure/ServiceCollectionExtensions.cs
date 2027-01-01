using Microsoft.Extensions.DependencyInjection;

using Wortoles.Format;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.GameData.Texts;
using Wortoles.Infrastructure.Install;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;
using Wortoles.Infrastructure.Settings;

namespace Wortoles.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWortolesInfrastructure(this IServiceCollection s) => s
        .AddWortolesFormat()
        .AddSingleton<ISettingsService, SettingsService>()
        .AddSingleton<ISaveLocator, SaveLocator>()
        .AddSingleton<ISaveSummaryReader, SaveSummaryReader>()
        .AddSingleton(TimeProvider.System)
        .AddSingleton<ISaveStore, FileSaveStore>()
        .AddSingleton<ISaveBackup, FileSaveBackup>()
        .AddSingleton<ISaveService, SaveService>()
        .AddSingleton<IGameVersionReader, GameVersionReader>()
        .AddSingleton<IInstalledGameService, InstalledGameService>()
        .AddSingleton<IGameTextsReader, GameTextsReader>()
        .AddSingleton<IGameTranslator, GameTranslator>()
        .AddSingleton<IGameCatalogReader, GameCatalogReader>()
        .AddSingleton<IGameData, GameDataService>();
}
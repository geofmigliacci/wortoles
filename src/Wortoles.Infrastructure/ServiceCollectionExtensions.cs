using Microsoft.Extensions.DependencyInjection;

using Wortoles.Format;
using Wortoles.Infrastructure.GameData;
using Wortoles.Infrastructure.Persistence;
using Wortoles.Infrastructure.Persistence.Storage;

namespace Wortoles.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWortolesInfrastructure(this IServiceCollection s) => s
        .AddWortolesFormat()
        .AddSingleton<ISaveLocator, SaveLocator>()
        .AddSingleton<ISaveSummaryReader, SaveSummaryReader>()
        .AddSingleton(TimeProvider.System)
        .AddSingleton<ISaveStore, FileSaveStore>()
        .AddSingleton<ISaveBackup, FileSaveBackup>()
        .AddSingleton<ISaveService, SaveService>()
        .AddSingleton<IGameData, GameDataService>();
}
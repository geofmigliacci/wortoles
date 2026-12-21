using Microsoft.Extensions.DependencyInjection;

using Serilog;

using Wortoles.App.Pages.Compendium;
using Wortoles.App.Pages.Inventory;
using Wortoles.App.Pages.Party;
using Wortoles.App.Pages.Ways;
using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Infrastructure;

namespace Wortoles.App;

public static class ServiceCollectionExtensions
{
    /// <summary>Everything the app needs: the core services, the session and dialogs, every view model and the main window.</summary>
    public static IServiceCollection AddWortolesApp(this IServiceCollection s) => s
        .AddWortolesInfrastructure()
        .AddLogging(b => b.AddSerilog())
        .AddSingleton<IItemIconProvider, ItemIconProvider>()
        .AddSingleton<IItemEffectText, ItemEffectText>()
        .AddSingleton<IGameProcessGuard, WartalesProcessGuard>()
        .AddSingleton<ISaveSession, SaveSession>()
        .AddSingleton<IDialogService, DialogService>()
        .AddTransient<NotificationViewModel>()
        .AddTransient<PartyViewModel>()
        .AddTransient<WalletViewModel>()
        .AddTransient<ChestViewModel>()
        .AddTransient<WaysViewModel>()
        .AddTransient<CompendiumViewModel>()
        .AddTransient<MainViewModel>()
        .AddTransient<MainWindow>();
}
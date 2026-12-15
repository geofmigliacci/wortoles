using Microsoft.Extensions.DependencyInjection;

using Wortoles.App.Services;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.App.Tests.Services;

/// <summary>The composition root: a page, service or dependency registered nowhere only fails when the app starts, so build it here.</summary>
public class ServiceRegistrationTests
{
    [Fact]
    public void EveryRegistration_CanBeBuilt_AndTheViewModelsShareTheSession()
    {
        using ServiceProvider services = Build(); // ValidateOnBuild also checks MainWindow's constructor

        MainViewModel vm = services.GetRequiredService<MainViewModel>();

        vm.Pages.Should().HaveCount(4);
        services.GetRequiredService<ISaveSession>().Should().BeSameAs(services.GetRequiredService<ISaveSession>());
        services.GetRequiredService<ISaveService>().Should().NotBeNull();
        services.GetRequiredService<MainViewModel>().Should().NotBeSameAs(vm);
    }

    private static ServiceProvider Build() => new ServiceCollection().AddWortolesApp()
        .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
}
using Microsoft.Extensions.DependencyInjection;

using Wortoles.App.Pages.Party;
using Wortoles.App.Shell;
using Wortoles.Infrastructure.Persistence;

namespace Wortoles.App.Tests.Services;

/// <summary>The composition root: a page, service or dependency registered nowhere only fails when the app starts, so build it here.</summary>
public class ServiceRegistrationTests
{
    [Fact]
    public void EveryRegistration_CanBeBuilt_AndTheViewModelsShareTheEditorAndItsPages()
    {
        using ServiceProvider services = Build(); // ValidateOnBuild also checks MainWindow's constructor

        MainViewModel vm = services.GetRequiredService<MainViewModel>();

        vm.Pages.Should().HaveCount(4);
        vm.Launcher.Editor.Should().BeSameAs(vm.Editor, "the launcher opens saves in the editor shown");
        vm.Party.Should().BeSameAs(services.GetRequiredService<PartyViewModel>(), "the editor fills the pages shown");
        vm.Notifications.Should().BeSameAs(services.GetRequiredService<NotificationViewModel>());
        services.GetRequiredService<ISaveService>().Should().NotBeNull();
    }

    private static ServiceProvider Build() => new ServiceCollection().AddWortolesApp()
        .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
}
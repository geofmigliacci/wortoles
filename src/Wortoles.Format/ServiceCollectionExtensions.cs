using Microsoft.Extensions.DependencyInjection;

using Wortoles.Format.Container;
using Wortoles.Format.Haxe;
using Wortoles.Format.Hxbit;

namespace Wortoles.Format;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddWortolesFormat(this IServiceCollection s) => s
        .AddSingleton<ISaveContainer, SaveContainer>()
        .AddSingleton<IObjectWalker, ObjectWalker>()
        .AddSingleton<IHaxeSerializer, HaxeSerializer>();
}
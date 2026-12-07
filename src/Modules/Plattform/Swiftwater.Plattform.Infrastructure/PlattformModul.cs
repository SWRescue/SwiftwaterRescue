using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Plattform.Application;
using Swiftwater.Plattform.Application.Abstraktionen;

namespace Swiftwater.Plattform.Infrastructure;

public static class PlattformModul
{
    /// <summary>Registriert das Modul Plattform mit Anwendungsfällen und Adaptern.</summary>
    public static IServiceCollection AddPlattformModul(this IServiceCollection services)
    {
        services.AddPlattformApplication();
        services.AddSingleton<IBuildInfo, BuildInfo>();
        return services;
    }
}

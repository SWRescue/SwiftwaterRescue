using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Plattform.Application;
using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.Plattform.Infrastructure.Mandanten;
using Swiftwater.Plattform.Infrastructure.Persistenz;

namespace Swiftwater.Plattform.Infrastructure;

public static class PlattformModul
{
    /// <summary>Registriert das Modul Plattform mit Anwendungsfällen, Persistenz und Adaptern.</summary>
    public static IServiceCollection AddPlattformModul(this IServiceCollection services)
    {
        services.AddPlattformApplication();
        services.AddSingleton<IBuildInfo, BuildInfo>();

        services.AddSystemDbContext<PlattformDbContext>();
        services.AddScoped<IMandantenSpeicher, MandantenSpeicher>();
        services.AddScoped<MandantKatalog>();
        services.AddScoped<IMandantKatalog>(sp => sp.GetRequiredService<MandantKatalog>());
        services.AddScoped<IEigeneDatenbanken>(sp => sp.GetRequiredService<MandantKatalog>());

        // Nach den Migrationen (Swiftwater.Infrastructure registriert diese zuerst)
        services.AddHostedService<StartMandanten>();
        return services;
    }
}

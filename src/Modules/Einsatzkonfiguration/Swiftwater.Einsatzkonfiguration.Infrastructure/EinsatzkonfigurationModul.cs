using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsatzkonfiguration.Application;
using Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Einsatzkonfiguration.Infrastructure;

public static class EinsatzkonfigurationModul
{
    /// <summary>Registriert das Modul Einsatzkonfiguration: Einsatztypen, Funktionen, Einrückoptionen, Spezialrollen, Vorlagen Externe.</summary>
    public static IServiceCollection AddEinsatzkonfigurationModul(this IServiceCollection services)
    {
        services.AddEinsatzkonfigurationApplication();
        services.AddMandantDbContext<KonfigurationDbContext>();
        services.AddScoped<IKonfigurationSpeicher, KonfigurationSpeicher>();
        return services;
    }
}

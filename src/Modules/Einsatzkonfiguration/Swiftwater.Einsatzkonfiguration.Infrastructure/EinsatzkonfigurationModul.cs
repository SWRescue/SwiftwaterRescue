using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Swiftwater.Einsatzkonfiguration.Application;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Einsatzkonfiguration.Infrastructure.Persistenz;
using Swiftwater.Einsatzkonfiguration.Infrastructure.Routing;
using Swiftwater.Infrastructure;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Einsatzkonfiguration.Infrastructure;

public static class EinsatzkonfigurationModul
{
    /// <summary>Registriert das Modul Einsatzkonfiguration: Einsatztypen, Funktionen, Einrückoptionen, Spezialrollen, Vorlagen Externe, Statusmeldungen.</summary>
    public static IServiceCollection AddEinsatzkonfigurationModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddEinsatzkonfigurationApplication();
        services.AddMandantDbContext<KonfigurationDbContext>();
        services.AddScoped<IKonfigurationSpeicher, KonfigurationSpeicher>();
        services.Configure<EinsatzkonfigurationKonfiguration>(konfiguration.GetSection(EinsatzkonfigurationKonfiguration.Abschnitt));
        services.AddSingleton<IRoutingdienst, Routingdienst>();
        services.AddHttpClient(Routingdienst.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(8);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(sp => Netzschutz.Handler(sp.GetRequiredService<IOptions<EinsatzkonfigurationKonfiguration>>().Value.InterneAdressenErlaubt));
        return services;
    }
}

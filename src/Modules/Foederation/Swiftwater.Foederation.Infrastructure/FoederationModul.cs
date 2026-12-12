using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Swiftwater.Foederation.Application;
using Swiftwater.Foederation.Infrastructure.Persistenz;
using Swiftwater.Infrastructure;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Foederation.Infrastructure;

public static class FoederationModul
{
    /// <summary>Registriert das Modul Foederation: Vereinbarungen, signierte Anfragen und interne Partner (PO-01 bis PO-03, PO-13, ADR 0006).</summary>
    public static IServiceCollection AddFoederationModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddFoederationApplication();
        services.AddMandantDbContext<FoederationDbContext>();
        services.AddScoped<IFoederationSpeicher, FoederationSpeicher>();
        services.Configure<FoederationKonfiguration>(konfiguration.GetSection(FoederationKonfiguration.Abschnitt));
        services.AddSingleton<IEigeneInstanz, EigeneInstanz>();
        services.AddScoped<IPartnerKanal, PartnerKanal>();
        services.AddHostedService<StillerPartnertest>();
        services.AddHttpClient(PartnerKanal.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(65);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue-Foederation/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(sp => Netzschutz.Handler(sp.GetRequiredService<IOptions<FoederationKonfiguration>>().Value.InterneAdressenErlaubt));
        return services;
    }
}

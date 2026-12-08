using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Swiftwater.Infrastructure;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Kommunikation.Application;
using Swiftwater.Kommunikation.Infrastructure.Dienste;
using Swiftwater.Kommunikation.Infrastructure.Persistenz;

namespace Swiftwater.Kommunikation.Infrastructure;

public static class KommunikationModul
{
    /// <summary>Registriert das Modul Kommunikation: Funk, E-Mail-Alarm und Erreichbarkeit.</summary>
    public static IServiceCollection AddKommunikationModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddKommunikationApplication();
        services.AddScoped<Swiftwater.SharedKernel.IEinsatzAnonymisierung, FunkAnonymisierung>();
        services.AddMandantDbContext<KommunikationDbContext>();
        services.AddScoped<IKommunikationSpeicher, KommunikationSpeicher>();
        services.Configure<KommunikationKonfiguration>(konfiguration.GetSection(KommunikationKonfiguration.Abschnitt));
        services.AddSingleton<IMailleser, Mailleser>();
        services.AddSingleton<IImapPostfach, ImapPostfach>();
        services.AddSingleton<ILivekitServer, LivekitServer>();
        services.AddSingleton<ITranskription, Transkriptionsdienst>();
        services.AddSingleton<Transkriptionsauftraege>();
        services.AddSingleton<ITranskriptionsauftraege>(sp => sp.GetRequiredService<Transkriptionsauftraege>());
        services.AddHostedService(sp => sp.GetRequiredService<Transkriptionsauftraege>());
        services.AddHttpClient(LivekitServer.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(8))
            .ConfigurePrimaryHttpMessageHandler(sp => Netzschutz.Handler(sp.GetRequiredService<IOptions<KommunikationKonfiguration>>().Value.InterneAdressenErlaubt));
        services.AddHttpClient(Transkriptionsdienst.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(60))
            .ConfigurePrimaryHttpMessageHandler(sp => Netzschutz.Handler(sp.GetRequiredService<IOptions<KommunikationKonfiguration>>().Value.InterneAdressenErlaubt));
        return services;
    }
}

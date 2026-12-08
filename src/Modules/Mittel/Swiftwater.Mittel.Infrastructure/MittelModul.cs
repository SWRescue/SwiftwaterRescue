using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Infrastructure.Persistenz;
using Swiftwater.Mittel.Infrastructure.Quellen;

namespace Swiftwater.Mittel.Infrastructure;

public static class MittelModul
{
    /// <summary>Registriert das Modul Mittel: Helikopter aus offenen ADS-B-Daten (Fahrzeuge folgen mit der nativen App).</summary>
    public static IServiceCollection AddMittelModul(this IServiceCollection services)
    {
        services.AddMittelApplication();
        services.AddMandantDbContext<MittelDbContext>();
        services.AddScoped<IMittelSpeicher, MittelSpeicher>();
        services.AddSingleton<IAdsbQuelle, Adsbdienst>();
        services.AddHttpClient(Adsbdienst.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(8);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(4), AutomaticDecompression = System.Net.DecompressionMethods.All });
        return services;
    }
}

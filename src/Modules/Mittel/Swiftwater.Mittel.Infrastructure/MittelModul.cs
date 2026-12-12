using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Infrastructure.Persistenz;
using Swiftwater.Mittel.Infrastructure.Quellen;

namespace Swiftwater.Mittel.Infrastructure;

public static class MittelModul
{
    /// <summary>Registriert das Modul Mittel: Helikopter aus offenen ADS-B-Daten und Fahrzeuge mit BLE-Beacon.</summary>
    public static IServiceCollection AddMittelModul(this IServiceCollection services)
    {
        services.AddMittelApplication();
        services.AddMandantDbContext<MittelDbContext>();
        services.AddScoped<IMittelSpeicher, MittelSpeicher>();
        services.AddScoped<IFahrzeugSpeicher, FahrzeugSpeicher>();
        services.AddScoped<Swiftwater.Mittel.Contracts.IFahrzeugVerzeichnis, FahrzeugVerzeichnis>();
        services.AddScoped<Swiftwater.SharedKernel.IEinsatzAnonymisierung, FahrzeugAnonymisierung>();
        services.AddScoped<Swiftwater.Einsaetze.Contracts.ITeilnahmeBeendet, FahrzeugTeilnahmeEnde>();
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

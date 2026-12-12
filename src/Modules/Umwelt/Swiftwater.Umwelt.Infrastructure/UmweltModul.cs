using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Infrastructure.Persistenz;
using Swiftwater.Umwelt.Infrastructure.Quellen;

namespace Swiftwater.Umwelt.Infrastructure;

public static class UmweltModul
{
    /// <summary>Registriert das Modul Umwelt: Pegel und Abfluss (Messstationen des BAFU), Wassertemperatur, Unwetterwarnungen und Fliessgeschwindigkeit.</summary>
    public static IServiceCollection AddUmweltModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddUmweltApplication();
        services.AddMandantDbContext<UmweltDbContext>();
        services.AddScoped<IUmweltSpeicher, UmweltSpeicher>();
        services.Configure<UmweltKonfiguration>(konfiguration.GetSection(UmweltKonfiguration.Abschnitt));
        services.AddSingleton<IHydroquelle, ExistenzQuelle>();
        services.AddSingleton<IHydroquelle, HydrodatenQuelle>();
        services.AddSingleton<IMessdatenQuelle, Messdatendienst>();
        services.AddSingleton<IUnwetterQuelle, Unwetterquelle>();
        services.AddSingleton<BafuDatenplattform>();
        services.AddSingleton<Kennlinienrechner>();
        services.AddSingleton<IKennlinienrechner>(sp => sp.GetRequiredService<Kennlinienrechner>());
        services.AddHostedService(sp => sp.GetRequiredService<Kennlinienrechner>());
        services.AddSingleton<IAbflussvorhersage, Abflussvorhersage>();
        services.AddHostedService<KennlinienNacht>();
        services.AddHttpClient(Unwetterquelle.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(20);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(5) });
        services.AddHttpClient(Hydro.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(15);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(5) });
        services.AddHttpClient(BafuDatenplattform.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(45);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
                c.DefaultRequestHeaders.Accept.ParseAdd("application/json");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(6) });
        return services;
    }
}

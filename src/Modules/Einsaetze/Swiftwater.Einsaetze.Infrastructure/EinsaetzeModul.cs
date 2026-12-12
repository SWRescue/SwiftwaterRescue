using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Infrastructure.Echtzeit;
using Swiftwater.Einsaetze.Infrastructure.Orte;
using Swiftwater.Einsaetze.Infrastructure.Persistenz;
using Swiftwater.Einsaetze.Infrastructure.Persistenz.Push;
using Swiftwater.Einsaetze.Infrastructure.Push;
using Swiftwater.Infrastructure;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Infrastructure;

public static class EinsaetzeModul
{
    /// <summary>Registriert das Modul Einsätze: Einsatz-Kern, Echtzeit (SignalR) und Push (Firebase).</summary>
    public static IServiceCollection AddEinsaetzeModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddEinsaetzeApplication();
        services.AddMandantDbContext<EinsatzDbContext>();
        services.AddSystemDbContext<PushDbContext>();
        services.AddScoped<IEinsatzSpeicher, EinsatzSpeicher>();
        services.AddScoped<IPushGeraeteSpeicher, PushGeraeteSpeicher>();
        services.AddScoped<IMeldungen, Meldungen>();
        services.AddScoped<PersonEreignisse>();
        services.AddScoped<IPersonDeaktiviert>(sp => sp.GetRequiredService<PersonEreignisse>());
        services.AddScoped<IPersonEntfernt>(sp => sp.GetRequiredService<PersonEreignisse>());
        services.AddScoped<IPersonVerwendet>(sp => sp.GetRequiredService<PersonEreignisse>());

        services.Configure<FirebaseEinstellungen>(konfiguration.GetSection(FirebaseEinstellungen.Abschnitt));
        services.AddSingleton<PushKonfiguration>();
        services.AddSingleton<IPushKonfiguration>(sp => sp.GetRequiredService<PushKonfiguration>());
        services.AddSingleton<PushWarteschlange>();
        services.AddHttpClient(FirebaseVersand.HttpClientName, c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddHostedService<FirebaseVersand>();
        services.AddMemoryCache();
        services.AddSingleton<IOrtsnamen, Ortsnamen>();
        services.AddHttpClient(Ortsnamen.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(5);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(() => Netzschutz.Handler(false));
        services.AddSignalR();
        return services;
    }
}

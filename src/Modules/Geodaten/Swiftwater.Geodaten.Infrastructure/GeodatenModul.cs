using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Infrastructure.Persistenz;
using Swiftwater.Geodaten.Infrastructure.Quellen;
using Swiftwater.Infrastructure;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Geodaten.Infrastructure;

public static class GeodatenModul
{
    /// <summary>Registriert das Modul Geodaten: Gewässernetz und Objekte am Gewässer aus PostGIS, PostGIS-API und Overpass.</summary>
    public static IServiceCollection AddGeodatenModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddGeodatenApplication();
        services.AddSystemDbContext<GeodatenDbContext>();
        services.AddScoped<IGeodatenSpeicher, GeodatenSpeicher>();
        services.Configure<GeodatenKonfiguration>(konfiguration.GetSection(GeodatenKonfiguration.Abschnitt));
        services.AddSingleton<IGeraeteanfragen, Geraeteanfragen>();
        services.AddSingleton<PostGisQuelle>();
        services.AddSingleton<IDatenbankquelle>(sp => sp.GetRequiredService<PostGisQuelle>());
        services.AddSingleton<IDatenbankquelle, PostGisApiQuelle>();
        services.AddSingleton<IOverpass, OverpassClient>();
        services.AddHttpClient(OverpassClient.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(15);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(sp => Netzschutz.Handler(sp.GetRequiredService<IOptions<GeodatenKonfiguration>>().Value.InterneAdressenErlaubt));
        services.AddHttpClient(PostGisApiQuelle.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(15);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = TimeSpan.FromSeconds(5) });
        return services;
    }
}

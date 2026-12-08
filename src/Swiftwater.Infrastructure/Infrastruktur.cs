using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.Infrastructure.EMail;
using Swiftwater.Infrastructure.Mandanten;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Infrastructure;

public static class Infrastruktur
{
    /// <summary>Name der Einstellung mit der Verbindung zu Application Insights (von Azure App Service gesetzt).</summary>
    public const string AppInsightsEinstellung = "APPLICATIONINSIGHTS_CONNECTION_STRING";

    /// <summary>
    /// Registriert die gemeinsame Technik. Telemetrie nach Application Insights nur, wenn eine
    /// Verbindung eingestellt ist; On-Premise (IIS) bleibt es beim normalen Protokoll (ADR 0008).
    /// </summary>
    public static IServiceCollection AddSwiftwaterInfrastruktur(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddMemoryCache();
        services.AddSingleton<IMailVersand, MailVersand>();

        // Schlüssel für Geheimnisse der Organisationen: in einem Ordner ausserhalb der Datenbank (Azure: Laufwerk der
        // App, das alle Instanzen teilen; IIS: Ordner mit Rechten nur für den App-Pool), sonst Standard von ASP.NET Core.
        var schutz = services.AddDataProtection().SetApplicationName("Swiftwater");
        if (konfiguration["DataProtection:Pfad"] is { Length: > 0 } pfad)
        {
            schutz.PersistKeysToFileSystem(new DirectoryInfo(pfad));
        }

        services.AddSingleton<IGeheimnisschutz, Geheimnisschutz>();
        services.AddSingleton<IDokumentSchreiber, Dokumente.PdfSchreiber>();
        services.AddSingleton<ITexte, Dokumente.Texte>();

        services.AddScoped<MandantKontext>();
        services.AddScoped<IMandantKontext>(sp => sp.GetRequiredService<MandantKontext>());
        services.AddScoped<IMandantKontextSetzen>(sp => sp.GetRequiredService<MandantKontext>());

        // Als erster gehosteter Dienst registriert: Die Datenbank steht, bevor andere Dienste starten.
        services.AddHostedService<MigrationenBeimStart>();

        if (!string.IsNullOrWhiteSpace(konfiguration[AppInsightsEinstellung]))
        {
            services.AddOpenTelemetry().UseAzureMonitor();
        }

        return services;
    }
}

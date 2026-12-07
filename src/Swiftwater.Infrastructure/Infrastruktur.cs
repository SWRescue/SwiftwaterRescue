using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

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

        if (!string.IsNullOrWhiteSpace(konfiguration[AppInsightsEinstellung]))
        {
            services.AddOpenTelemetry().UseAzureMonitor();
        }

        return services;
    }
}

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Swiftwater.Assistent.Application;
using Swiftwater.Assistent.Infrastructure.Persistenz;
using Swiftwater.Infrastructure;
using Swiftwater.Infrastructure.Datenbank;

namespace Swiftwater.Assistent.Infrastructure;

public static class AssistentModul
{
    /// <summary>Registriert das Modul Assistent: AI-Assistent mit Freigaben, Datenschutz und Verbrauch (AI-01 bis AI-08).</summary>
    public static IServiceCollection AddAssistentModul(this IServiceCollection services, IConfiguration konfiguration)
    {
        services.AddAssistentApplication();
        services.AddMandantDbContext<AssistentDbContext>();
        services.AddScoped<IAssistentSpeicher, AssistentSpeicher>();
        services.Configure<AssistentKonfiguration>(konfiguration.GetSection(AssistentKonfiguration.Abschnitt));
        services.AddScoped<ISprachmodell, Sprachmodell>();
        services.AddHttpClient(Sprachmodell.HttpClientName, c =>
            {
                c.Timeout = TimeSpan.FromSeconds(200);
                c.DefaultRequestHeaders.UserAgent.ParseAdd("SwiftwaterRescue/1.0");
            })
            .ConfigurePrimaryHttpMessageHandler(sp => Netzschutz.Handler(sp.GetRequiredService<IOptions<AssistentKonfiguration>>().Value.InterneAdressenErlaubt));
        return services;
    }
}

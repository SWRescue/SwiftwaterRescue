using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Application;

public static class DokumenteApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddDokumenteApplication(this IServiceCollection services)
    {
        services.AddScoped<Leserdienst>();
        services.AddScoped<IMitgliederAbfrage, MitgliederAbfrage>();
        Handler<AblageLesen>(services);
        Handler<Redaktion>(services);
        Handler<AblageVerwaltung>(services);
        Handler<Vorschlaege>(services);
        Handler<Externe>(services);
        Handler<Fotos>(services);
        services.AddScoped<IFaelligkeit, Bestaetigungserinnerung>();
        services.AddScoped<ITeilnahmeBeendet, DokumenteTeilnahmeEnde>();
        services.AddScoped<IPersonEntfernt, DokumentePersonEntfernt>();
        return services;
    }

    private static void Handler<T>(IServiceCollection services)
        where T : class
    {
        services.AddScoped<T>();
        foreach (var schnittstelle in typeof(T).GetInterfaces().Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IHandler<,>)))
        {
            services.AddScoped(schnittstelle, sp => sp.GetRequiredService<T>());
        }
    }
}

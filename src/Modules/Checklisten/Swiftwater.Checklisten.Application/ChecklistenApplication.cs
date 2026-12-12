using Microsoft.Extensions.DependencyInjection;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Application;

public static class ChecklistenApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddChecklistenApplication(this IServiceCollection services)
    {
        services.AddScoped<IMitgliedernamen, Mitgliedernamen>();
        services.AddScoped<Einsaetze.Contracts.IReviewquelle, ChecklistenReviewquelle>();
        services.AddScoped<Fahrzeugkontrollen>();
        services.AddScoped<Organisation.Contracts.IKalenderQuelle, FahrzeugkontrollenKalender>();
        Handler<ChecklistenVerwaltung>(services);
        Handler<ChecklistenAusfuellen>(services);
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

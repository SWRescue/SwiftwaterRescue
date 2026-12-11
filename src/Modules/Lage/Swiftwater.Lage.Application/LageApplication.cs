using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

public static class LageApplication
{
    /// <summary>Registriert die Handler der Anwendungsfälle des Moduls.</summary>
    public static IServiceCollection AddLageApplication(this IServiceCollection services)
    {
        Handler<LageImEinsatz>(services);
        Handler<OeffentlicheLage>(services);
        Handler<Standorte>(services);
        Handler<Einstellungen>(services);
        services.AddScoped<IStandortEmpfaenger>(sp => sp.GetRequiredService<LageImEinsatz>());
        services.AddScoped<IPersonEntfernt, LagePersonEntfernt>();
        services.AddScoped<IEinsatzorte, Einsatzorte>();
        services.AddScoped<IKonzeptlage, Konzeptlage>();
        services.AddScoped<ILageverlauf, Lageverlauf>();
        services.AddScoped<ILagestand, Lagestand>();
        services.AddScoped<IDatenquellen, LageDatenquellen>();
        return services;
    }

    /// <summary>Eine Klasse mit mehreren Anwendungsfällen: je implementiertes IHandler dieselbe Instanz der Anfrage.</summary>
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

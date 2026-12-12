using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsatzkonfiguration.Application;

public static class EinsatzkonfigurationApplication
{
    /// <summary>Registriert die Anwendungsfälle des Moduls Einsatzkonfiguration.</summary>
    public static IServiceCollection AddEinsatzkonfigurationApplication(this IServiceCollection services)
    {
        services.AddScoped<IEinsatzkonfiguration, Einsatzkonfiguration>();
        services.AddScoped<IHandler<KonfigurationAbfrage, EinsatzkonfigurationDto>, KonfigurationAbfrageHandler>();
        services.AddScoped<IHandler<MeineEinsatztypenAbfrage, IReadOnlyList<EinsatztypKurzDto>>, MeineEinsatztypenAbfrageHandler>();
        services.AddScoped<IHandler<EinsatztypSpeichernBefehl, EinsatztypDto>, EinsatztypSpeichernHandler>();
        services.AddScoped<IHandler<FunktionenSpeichernBefehl, EinsatztypDto>, FunktionenSpeichernHandler>();
        services.AddScoped<IHandler<EinsatztypEntfernenBefehl, Erledigt>, EinsatztypEntfernenHandler>();
        services.AddScoped<IHandler<EinrueckoptionLoeschenBefehl, Erledigt>, EinrueckoptionLoeschenHandler>();
        services.AddScoped<IHandler<SpezialrolleLoeschenBefehl, Erledigt>, SpezialrolleLoeschenHandler>();
        services.AddScoped<IHandler<ReihenfolgeBefehl, Erledigt>, ReihenfolgeHandler>();
        services.AddScoped<IHandler<EinrueckoptionSpeichernBefehl, EinrueckoptionDto>, EinrueckoptionSpeichernHandler>();
        services.AddScoped<IHandler<SpezialrolleSpeichernBefehl, SpezialrolleDto>, SpezialrolleSpeichernHandler>();
        services.AddScoped<IHandler<VorlagenAbfrage, IReadOnlyList<VorlageExterneDto>>, VorlagenAbfrageHandler>();
        services.AddScoped<IHandler<VorlageSpeichernBefehl, VorlageExterneDto>, VorlageSpeichernHandler>();
        services.AddScoped<IHandler<VorlageEntfernenBefehl, Erledigt>, VorlageEntfernenHandler>();
        services.AddScoped<IHandler<EinsatzeinstellungenSpeichernBefehl, EinsatzeinstellungenDto>, EinsatzeinstellungenSpeichernHandler>();
        services.AddScoped<IHandler<StatusvorgabenAbfrage, StatusvorgabenDto>, StatusvorgabenAbfrageHandler>();
        services.AddScoped<IHandler<StatusvorgabenSpeichernBefehl, StatusvorgabenDto>, StatusvorgabenSpeichernHandler>();
        services.AddScoped<IHandler<RoutingTestBefehl, RoutingErgebnisDto>, RoutingTestHandler>();
        return services;
    }
}

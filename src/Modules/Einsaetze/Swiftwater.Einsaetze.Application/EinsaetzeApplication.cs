using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

public static class EinsaetzeApplication
{
    /// <summary>Registriert die Anwendungsfälle des Moduls Einsätze.</summary>
    public static IServiceCollection AddEinsaetzeApplication(this IServiceCollection services)
    {
        services.AddScoped<EinsatzDienst>();
        services.AddScoped<IEinsatzVerzeichnis, EinsatzVerzeichnis>();
        services.AddScoped<IEinsatzZugriff, EinsatzZugriff>();
        services.AddScoped<ITeilnahmeVerlauf, TeilnahmeVerlauf>();
        services.AddScoped<ISystemstart, Systemstarter>();
        services.AddScoped<IPlanungsstart, Planungsstarter>();
        services.AddScoped<IUebungsablauf, Uebungsablauf>();
        services.AddScoped<IGeraeteversand, Geraeteversand>();
        services.AddScoped<IAufzeichnungsspur, Aufzeichnungsspur>();
        services.AddScoped<IHandler<AufzeichnungSteuernBefehl, Erledigt>, AufzeichnungSteuernHandler>();
        services.AddScoped<IHandler<AufzeichnungenAbfrage, IReadOnlyList<AufgezeichneterEinsatzDto>>, AufzeichnungenAbfrageHandler>();
        services.AddScoped<IHandler<ReplayAbfrage, ReplayDto>, ReplayAbfrageHandler>();
        services.AddScoped<IHandler<EinsatzstatistikAbfrage, EinsatzstatistikDto>, EinsatzstatistikAbfrageHandler>();
        services.AddScoped<IHandler<PersonenstatistikAbfrage, PersonenstatistikDto>, PersonenstatistikAbfrageHandler>();
        services.AddScoped<IHandler<MeineStatistikAbfrage, PersonenstatistikDto>, MeineStatistikAbfrageHandler>();
        services.AddScoped<IHandler<MeineEinsaetzeAbfrage, MeineEinsaetzeDto>, MeineEinsaetzeAbfrageHandler>();
        services.AddScoped<IHandler<MeinLogAbfrage, IReadOnlyList<EinsatzlogDto>>, MeinLogAbfrageHandler>();
        services.AddScoped<IHandler<MeinReplayAbfrage, ReplayDto>, MeinReplayAbfrageHandler>();
        services.AddScoped<IHandler<EinsichtAbfrage, EinsichtDto>, EinsichtAbfrageHandler>();
        services.AddScoped<IHandler<EinsichtSpeichernBefehl, EinsichtDto>, EinsichtSpeichernHandler>();
        services.AddScoped<Anonymisierer>();
        services.AddScoped<IHandler<AnonymisierungAbfrage, AnonymisierungDto>, AnonymisierungAbfrageHandler>();
        services.AddScoped<IHandler<AnonymisierungSpeichernBefehl, AnonymisierungDto>, AnonymisierungSpeichernHandler>();
        services.AddScoped<IHandler<AnonymisierbareAbfrage, IReadOnlyList<AnonymisierbarerEinsatzDto>>, AnonymisierbareAbfrageHandler>();
        services.AddScoped<IHandler<AnonymisierenBefehl, AnonymisierungsergebnisDto>, AnonymisierenHandler>();
        services.AddScoped<IHandler<AnzeigeAufhebenBefehl, AnonymisierungsergebnisDto>, AnzeigeAufhebenHandler>();
        services.AddScoped<IFaelligkeit, Anonymisierungslauf>();
        services.AddScoped<IAufbewahrungsfristen, Aufbewahrungsfristen>();
        services.AddScoped<IHandler<AufzeichnungLoeschenBefehl, Erledigt>, AufzeichnungLoeschenHandler>();
        services.AddScoped<IHandler<EinsaetzeAbfrage, IReadOnlyList<EinsatzKurzDto>>, EinsaetzeAbfrageHandler>();
        services.AddScoped<IHandler<AufgebotOptionenAbfrage, AufgebotOptionenDto>, AufgebotOptionenAbfrageHandler>();
        services.AddScoped<IHandler<LageAbfrage, EinsatzLageDto>, LageAbfrageHandler>();
        services.AddScoped<IHandler<EinsatzlogAbfrage, IReadOnlyList<EinsatzlogDto>>, EinsatzlogAbfrageHandler>();
        services.AddScoped<IHandler<EinsatzStartenBefehl, EinsatzKurzDto>, EinsatzStartenHandler>();
        services.AddScoped<IHandler<AnnehmenBefehl, Erledigt>, AnnehmenHandler>();
        services.AddScoped<IHandler<AustretenBefehl, Erledigt>, AustretenHandler>();
        services.AddScoped<IHandler<SpezialrolleSetzenBefehl, Erledigt>, SpezialrolleSetzenHandler>();
        services.AddScoped<IHandler<EinsatzkraftEntfernenBefehl, Erledigt>, EinsatzkraftEntfernenHandler>();
        services.AddScoped<IHandler<NachbietenBefehl, Erledigt>, NachbietenHandler>();
        services.AddScoped<IHandler<BeitrittBefehl, Erledigt>, BeitrittHandler>();
        services.AddScoped<IHandler<BeendenBefehl, Erledigt>, BeendenHandler>();
        services.AddScoped<IHandler<StandortBefehl, Erledigt>, StandortHandler>();
        services.AddScoped<IHandler<NachrichtSendenBefehl, NachrichtDto>, NachrichtSendenHandler>();
        services.AddScoped<IHandler<GelesenBefehl, Erledigt>, GelesenHandler>();
        services.AddScoped<RettlingHandler>();
        services.AddScoped<IHandler<RettlingSpeichernBefehl, RettlingDto>>(sp => sp.GetRequiredService<RettlingHandler>());
        services.AddScoped<IHandler<FundortBefehl, RettlingDto>>(sp => sp.GetRequiredService<RettlingHandler>());
        services.AddScoped<IHandler<GerettetBefehl, RettlingDto>>(sp => sp.GetRequiredService<RettlingHandler>());
        services.AddScoped<IHandler<RettlingEntfernenBefehl, Erledigt>>(sp => sp.GetRequiredService<RettlingHandler>());
        services.AddScoped<ExterneHandler>();
        services.AddScoped<IHandler<ExterneSpeichernBefehl, ExterneDto>>(sp => sp.GetRequiredService<ExterneHandler>());
        services.AddScoped<IHandler<ExterneEntfernenBefehl, Erledigt>>(sp => sp.GetRequiredService<ExterneHandler>());
        services.AddScoped<IHandler<TestalarmBefehl, Erledigt>, TestalarmHandler>();
        services.AddScoped<PushGeraetHandler>();
        services.AddScoped<IHandler<PushGeraetAnmeldenBefehl, Erledigt>>(sp => sp.GetRequiredService<PushGeraetHandler>());
        services.AddScoped<IHandler<PushGeraetAbmeldenBefehl, Erledigt>>(sp => sp.GetRequiredService<PushGeraetHandler>());
        services.AddScoped<IHandler<PushKonfigurationAbfrage, PushKonfigurationDto>, PushKonfigurationAbfrageHandler>();
        return services;
    }
}

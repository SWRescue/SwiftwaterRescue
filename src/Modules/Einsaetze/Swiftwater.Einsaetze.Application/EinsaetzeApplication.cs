using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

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
        services.AddScoped<Reviewsiegel>();
        services.AddScoped<IHandler<LagebildPdfBefehl, Dokumentdatei>, LagebildPdfHandler>();
        services.AddScoped<Swiftwater.Organisation.Contracts.IEinsatzarchivquelle, Einsatzarchivquelle>();
        services.AddScoped<IHandler<RevieweinrichtungAbfrage, RevieweinrichtungDto>, RevieweinrichtungAbfrageHandler>();
        services.AddScoped<IHandler<RevieweinrichtungSpeichernBefehl, RevieweinrichtungDto>, RevieweinrichtungSpeichernHandler>();
        services.AddScoped<IHandler<ReviewAbfrage, ReviewDto>, ReviewAbfrageHandler>();
        services.AddScoped<IHandler<ReviewSpeichernBefehl, ReviewDto>, ReviewSpeichernHandler>();
        services.AddScoped<IHandler<ReviewStatusBefehl, ReviewDto>, ReviewStatusHandler>();
        services.AddScoped<ReviewbildHandler>();
        services.AddScoped<IHandler<FeedbackAbfrage, FeedbackDto>, FeedbackAbfrageHandler>();
        services.AddScoped<FeedbackAnfordernHandler>();
        services.AddScoped<IHandler<FeedbackAnfordernBefehl, FeedbackAngefordertDto>>(sp => sp.GetRequiredService<FeedbackAnfordernHandler>());
        services.AddScoped<IHandler<FeedbackSchliessenBefehl, FeedbackDto>>(sp => sp.GetRequiredService<FeedbackAnfordernHandler>());
        services.AddScoped<MeinFeedbackHandler>();
        services.AddScoped<IHandler<MeineFeedbacksAbfrage, MeineFeedbacksDto>>(sp => sp.GetRequiredService<MeinFeedbackHandler>());
        services.AddScoped<IHandler<MeinFeedbackSpeichernBefehl, MeinFeedbackDto>>(sp => sp.GetRequiredService<MeinFeedbackHandler>());
        services.AddScoped<IHandler<ReviewlogAbfrage, IReadOnlyList<EinsatzlogDto>>, ReviewlogAbfrageHandler>();
        services.AddScoped<IHandler<ReviewbildHinzufuegenBefehl, ReviewbildDto>>(sp => sp.GetRequiredService<ReviewbildHandler>());
        services.AddScoped<IHandler<ReviewbildAendernBefehl, ReviewbildDto>>(sp => sp.GetRequiredService<ReviewbildHandler>());
        services.AddScoped<IHandler<ReviewbildEntfernenBefehl, Erledigt>>(sp => sp.GetRequiredService<ReviewbildHandler>());
        services.AddScoped<IHandler<ReviewbildAbfrage, Dokumentdatei>, ReviewbildAbfrageHandler>();
        services.AddScoped<IHandler<ReviewDokumentAbfrage, Dokumentdatei>, ReviewDokumentAbfrageHandler>();
        services.AddScoped<IHandler<ReviewsicherungAbfrage, Dokumentdatei>, ReviewsicherungAbfrageHandler>();
        services.AddScoped<IHandler<MeinReviewAbfrage, ReviewDto>, MeinReviewAbfrageHandler>();
        services.AddScoped<IHandler<MeinReviewbildAbfrage, Dokumentdatei>, MeinReviewbildAbfrageHandler>();
        services.AddScoped<IHandler<MeinReviewDokumentAbfrage, Dokumentdatei>, MeinReviewDokumentAbfrageHandler>();
        services.AddScoped<IHandler<MeineReviewsicherungAbfrage, Dokumentdatei>, MeineReviewsicherungAbfrageHandler>();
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

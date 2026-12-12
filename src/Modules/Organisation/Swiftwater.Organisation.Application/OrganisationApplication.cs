using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Organisation.Application.Ausbildung;
using Swiftwater.Organisation.Application.Datenschutz;
using Swiftwater.Organisation.Application.Einstellungen;
using Swiftwater.Organisation.Application.Gruppen;
using Swiftwater.Organisation.Application.Verfuegbarkeit;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Application;

public static class OrganisationApplication
{
    /// <summary>Registriert die Anwendungsfälle des Moduls Organisation.</summary>
    public static IServiceCollection AddOrganisationApplication(this IServiceCollection services)
    {
        services.AddScoped<VerfuegbarkeitDienst>();
        services.AddScoped<IGruppenVerzeichnis, GruppenVerzeichnis>();
        services.AddScoped<IOrganisationsvorgaben, Organisationsvorgaben>();
        services.AddScoped<IVerfuegbarkeitVerzeichnis, VerfuegbarkeitVerzeichnis>();

        services.AddScoped<RechtlichesHandler>();
        services.AddScoped<IHandler<RechtlichesAbfrage, RechtlichesDto>>(sp => sp.GetRequiredService<RechtlichesHandler>());
        services.AddScoped<IHandler<RechtlichesSpeichernBefehl, RechtlichesDto>>(sp => sp.GetRequiredService<RechtlichesHandler>());
        services.AddScoped<IHandler<RechtlicheSeiteAbfrage, RechtlicheSeiteDto>>(sp => sp.GetRequiredService<RechtlichesHandler>());
        services.AddScoped<DatenschutzHandler>();
        services.AddScoped<IEinsatzsicherung, Einsatzsicherer>();
        services.AddScoped<EinsatzarchivHandler>();
        services.AddScoped<IHandler<EinsatzarchivBefehl, Exportdownload>>(sp => sp.GetRequiredService<EinsatzarchivHandler>());
        services.AddScoped<IHandler<EinsatzarchivInfoAbfrage, EinsatzarchivInfoDto>>(sp => sp.GetRequiredService<EinsatzarchivHandler>());
        services.AddScoped<IHandler<DatenschutzauszugBefehl, Exportdownload>>(sp => sp.GetRequiredService<DatenschutzHandler>());
        services.AddScoped<IHandler<DatenexportBefehl, Exportdownload>>(sp => sp.GetRequiredService<DatenschutzHandler>());
        services.AddScoped<IHandler<DatenschutzverlaufAbfrage, IReadOnlyList<DatenschutzauszugDto>>>(sp => sp.GetRequiredService<DatenschutzHandler>());
        services.AddScoped<IHandler<GruppenAbfrage, IReadOnlyList<GruppeDto>>, GruppenAbfrageHandler>();
        services.AddScoped<IHandler<GruppeSpeichernBefehl, GruppeDto>, GruppeSpeichernHandler>();
        services.AddScoped<IHandler<GruppeEntfernenBefehl, Erledigt>, GruppeEntfernenHandler>();

        services.AddScoped<IHandler<MeineVerfuegbarkeitAbfrage, MeineVerfuegbarkeitDto>, MeineVerfuegbarkeitAbfrageHandler>();
        services.AddScoped<IHandler<VerfuegbarkeitAbfrage, VerfuegbarkeitDto>, VerfuegbarkeitAbfrageHandler>();
        services.AddScoped<IHandler<AbwesenheitSpeichernBefehl, AbwesenheitDto>, AbwesenheitSpeichernHandler>();
        services.AddScoped<IHandler<AbwesenheitBeendenBefehl, Erledigt>, AbwesenheitBeendenHandler>();
        services.AddScoped<IHandler<RegelSpeichernBefehl, RegelDto>, RegelSpeichernHandler>();
        services.AddScoped<IHandler<RegelEntfernenBefehl, Erledigt>, RegelEntfernenHandler>();
        services.AddScoped<IHandler<KalenderAbfrage, IReadOnlyList<KalenderEintragDto>>, KalenderAbfrageHandler>();

        services.AddScoped<IHandler<FaehigkeitenAbfrage, IReadOnlyList<FaehigkeitDto>>, FaehigkeitenAbfrageHandler>();
        services.AddScoped<IHandler<FaehigkeitSpeichernBefehl, FaehigkeitDto>, FaehigkeitSpeichernHandler>();
        services.AddScoped<IHandler<FaehigkeitEntfernenBefehl, EntferntDto>, FaehigkeitEntfernenHandler>();
        services.AddScoped<IHandler<MeineAusbildungAbfrage, MeineAusbildungDto>, MeineAusbildungAbfrageHandler>();
        services.AddScoped<IHandler<AusbildungUebersichtAbfrage, AusbildungUebersichtDto>, AusbildungUebersichtAbfrageHandler>();
        services.AddScoped<IHandler<AusbildungErfassenBefehl, AusbildungDto>, AusbildungErfassenHandler>();
        services.AddScoped<IHandler<AusbildungEntfernenBefehl, Erledigt>, AusbildungEntfernenHandler>();

        services.AddScoped<IHandler<EinstellungenAbfrage, EinstellungenDto>, EinstellungenAbfrageHandler>();
        services.AddScoped<IHandler<EinstellungenSpeichernBefehl, EinstellungenDto>, EinstellungenSpeichernHandler>();
        services.AddScoped<IHandler<ApplogAbfrage, ApplogDto>, ApplogAbfrageHandler>();
        return services;
    }
}

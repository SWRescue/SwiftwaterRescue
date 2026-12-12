using Microsoft.Extensions.DependencyInjection;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Application.Konten;
using Swiftwater.Identitaet.Application.Organisation;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application;

public static class IdentitaetApplication
{
    /// <summary>Registriert die Anwendungsfälle des Moduls Identität.</summary>
    public static IServiceCollection AddIdentitaetApplication(this IServiceCollection services)
    {
        services.AddScoped<KontoDienste>();
        services.AddScoped<KontoAnlage>();
        services.AddScoped<BerechtigungenDienst>();
        services.AddScoped<IBerechtigungen>(sp => sp.GetRequiredService<BerechtigungenDienst>());
        services.AddScoped<IMitgliederVerzeichnis, MitgliederVerzeichnis>();
        services.AddScoped<IRollenVerzeichnis, RollenVerzeichnis>();
        services.AddScoped<DirektanrufHandler>();
        services.AddScoped<IDirektanruf>(sp => sp.GetRequiredService<DirektanrufHandler>());
        services.AddScoped<IHandler<DirektanrufAbfrage, DirektanrufDto>>(sp => sp.GetRequiredService<DirektanrufHandler>());
        services.AddScoped<IHandler<DirektanrufSpeichernBefehl, DirektanrufDto>>(sp => sp.GetRequiredService<DirektanrufHandler>());
        services.AddScoped<IHandler<MeinTelefonAbfrage, TelefonDto>>(sp => sp.GetRequiredService<DirektanrufHandler>());
        services.AddScoped<IHandler<MeinTelefonSetzenBefehl, TelefonDto>>(sp => sp.GetRequiredService<DirektanrufHandler>());
        services.AddScoped<IHandler<MitgliedTelefonSetzenBefehl, TelefonDto>>(sp => sp.GetRequiredService<DirektanrufHandler>());

        services.AddScoped<IHandler<AnmeldenBefehl, AnmeldungDto>, AnmeldenHandler>();
        services.AddScoped<IHandler<ZweiFaktorAnmeldenBefehl, TokenDto>, ZweiFaktorAnmeldenHandler>();
        services.AddScoped<IHandler<ErneuernBefehl, TokenDto>, ErneuernHandler>();
        services.AddScoped<IHandler<AbmeldenBefehl, Erledigt>, AbmeldenHandler>();
        services.AddScoped<IHandler<IchAbfrage, IchDto>, IchAbfrageHandler>();
        services.AddScoped<IHandler<EinladungBeantwortenBefehl, Erledigt>, EinladungBeantwortenHandler>();
        services.AddScoped<IHandler<PasswortregelnAbfrage, PasswortregelnDto>, PasswortregelnAbfrageHandler>();
        services.AddScoped<IHandler<PasswortAendernBefehl, Erledigt>, PasswortAendernHandler>();
        services.AddScoped<IHandler<PasswortVergessenBefehl, Erledigt>, PasswortVergessenHandler>();
        services.AddScoped<IHandler<PasswortNeuBefehl, Erledigt>, PasswortNeuHandler>();
        services.AddScoped<IHandler<ZweiFaktorEinrichtenBefehl, ZweiFaktorSchluesselDto>, ZweiFaktorEinrichtenHandler>();
        services.AddScoped<IHandler<ZweiFaktorBestaetigenBefehl, WiederherstellungscodesDto>, ZweiFaktorBestaetigenHandler>();
        services.AddScoped<IHandler<ZweiFaktorAendernBefehl, WiederherstellungscodesDto>, ZweiFaktorAendernHandler>();
        services.AddScoped<IHandler<ProfilAendernBefehl, Erledigt>, ProfilAendernHandler>();
        services.AddScoped<IHandler<ProfilbildBefehl, Erledigt>, ProfilbildHandler>();
        services.AddScoped<IHandler<SitzungenAbfrage, IReadOnlyList<SitzungDto>>, SitzungenAbfrageHandler>();
        services.AddScoped<IHandler<SitzungBeendenBefehl, Erledigt>, SitzungBeendenHandler>();

        services.AddScoped<IHandler<MeineRechteAbfrage, MeineRechteDto>, MeineRechteAbfrageHandler>();
        services.AddScoped<IHandler<RollenAbfrage, IReadOnlyList<RolleDto>>, RollenAbfrageHandler>();
        services.AddScoped<IHandler<RolleSpeichernBefehl, RolleDto>, RolleSpeichernHandler>();
        services.AddScoped<IHandler<RolleEntfernenBefehl, Erledigt>, RolleEntfernenHandler>();
        services.AddScoped<IHandler<MitgliederAbfrage, IReadOnlyList<MitgliedDto>>, MitgliederAbfrageHandler>();
        services.AddScoped<IHandler<VersionenAbfrage, IReadOnlyList<GeraeteversionDto>>, VersionenAbfrageHandler>();
        services.AddScoped<IHandler<MitgliedAufnehmenBefehl, MitgliedDto>, MitgliedAufnehmenHandler>();
        services.AddScoped<IHandler<RollenZuweisenBefehl, Erledigt>, RollenZuweisenHandler>();
        services.AddScoped<IHandler<PasswortZuruecksetzenBefehl, Erledigt>, PasswortZuruecksetzenHandler>();
        services.AddScoped<IHandler<ZweiFaktorZuruecksetzenBefehl, Erledigt>, ZweiFaktorZuruecksetzenHandler>();
        services.AddScoped<IHandler<RichtlinieAbfrage, RichtlinieDto>, RichtlinieAbfrageHandler>();
        services.AddScoped<IHandler<RichtlinieSpeichernBefehl, RichtlinieDto>, RichtlinieSpeichernHandler>();
        services.AddScoped<IHandler<SystemadministratorEinsetzenBefehl, MitgliedDto>, SystemadministratorEinsetzenHandler>();
        services.AddScoped<IHandler<MitgliedAktivSetzenBefehl, Erledigt>, MitgliedAktivSetzenHandler>();
        services.AddScoped<IHandler<MitgliedEntfernenBefehl, MitgliedEntferntDto>, MitgliedEntfernenHandler>();
        return services;
    }
}

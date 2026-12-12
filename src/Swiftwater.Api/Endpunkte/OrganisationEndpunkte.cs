using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Application.Organisation;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Mitglieder, Benutzerrollen und Richtlinie einer Organisation (BE-01 bis BE-08).</summary>
internal static class OrganisationEndpunkte
{
    public static IEndpointRouteBuilder MapOrganisationEndpunkte(this IEndpointRouteBuilder app)
    {
        var gruppe = app.MapMandantGruppe().WithTags("Organisation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        gruppe.MapGet("/meine-rechte", async (HttpContext http, IHandler<MeineRechteAbfrage, MeineRechteDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MeineRechteAbfrage(http.User.KontoId()), ct)).AlsAntwort())
            .WithName("MeineRechteAbfragen")
            .WithSummary("Eigene Rechte in dieser Organisation; die Oberfläche blendet danach aus, geprüft wird im Server.")
            .Produces<MeineRechteDto>()
            .RequireAuthorization(Policies.Mitglied);

        var rollenLesen = Policies.Recht(Rechte.BenutzerrollenVerwalten, Rechte.BenutzerVerwalten);
        var rollenAendern = Policies.Recht(Rechte.BenutzerrollenVerwalten);
        var benutzer = Policies.Recht(Rechte.BenutzerVerwalten);

        gruppe.MapGet("/rollen", async (IHandler<RollenAbfrage, IReadOnlyList<RolleDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new RollenAbfrage(), ct)).AlsAntwort())
            .WithName("RollenAbfragen")
            .WithSummary("Benutzerrollen der Organisation.")
            .Produces<IReadOnlyList<RolleDto>>()
            .RequireAuthorization(rollenLesen);

        gruppe.MapPost("/rollen", async (RolleSpeichernAnfrage daten, HttpContext http, IHandler<RolleSpeichernBefehl, RolleDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RolleSpeichernBefehl(http.User.KontoId(), null, daten), ct)).AlsAntwort())
            .WithName("RolleAnlegen")
            .WithSummary("Neue Benutzerrolle; nur mit Rechten, die man selbst hat (BE-04).")
            .Produces<RolleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(rollenAendern);

        gruppe.MapPut("/rollen/{id:guid}", async (Guid id, RolleSpeichernAnfrage daten, HttpContext http, IHandler<RolleSpeichernBefehl, RolleDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RolleSpeichernBefehl(http.User.KontoId(), id, daten), ct)).AlsAntwort())
            .WithName("RolleAendern")
            .WithSummary("Benutzerrolle ändern; die Rolle Systemadministrator ist fest (BE-03).")
            .Produces<RolleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(rollenAendern);

        gruppe.MapDelete("/rollen/{id:guid}", async (Guid id, HttpContext http, IHandler<RolleEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new RolleEntfernenBefehl(http.User.KontoId(), id), ct)).AlsAntwort())
            .WithName("RolleEntfernen")
            .WithSummary("Benutzerrolle löschen; Zuweisungen fallen weg.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(rollenAendern);

        gruppe.MapGet("/versionen", async (IHandler<VersionenAbfrage, IReadOnlyList<GeraeteversionDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new VersionenAbfrage(), ct)).AlsAntwort())
            .WithName("VersionenAbfragen")
            .WithSummary("Angemeldete Geräte der Personen mit der gemeldeten App-Version (VS-07).")
            .Produces<IReadOnlyList<GeraeteversionDto>>()
            .RequireAuthorization(Policies.Recht(Rechte.VersionenEinsehen));

        gruppe.MapGet("/mitglieder", async (IHandler<MitgliederAbfrage, IReadOnlyList<MitgliedDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new MitgliederAbfrage(), ct)).AlsAntwort())
            .WithName("MitgliederAbfragen")
            .WithSummary("Mitglieder und offene Einladungen der Organisation.")
            .Produces<IReadOnlyList<MitgliedDto>>()
            .RequireAuthorization(benutzer);

        gruppe.MapPost("/mitglieder", async (MitgliedAufnehmenAnfrage daten, HttpContext http, IHandler<MitgliedAufnehmenBefehl, MitgliedDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MitgliedAufnehmenBefehl(http.User.KontoId(), daten), ct)).AlsAntwort())
            .WithName("MitgliedAufnehmen")
            .WithSummary("Neues Konto anlegen oder ein bestehendes einladen (es muss die Einladung annehmen).")
            .Produces<MitgliedDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(benutzer);

        gruppe.MapPut("/mitglieder/{kontoId:guid}/rollen", async (Guid kontoId, RollenZuweisenAnfrage daten, HttpContext http, IHandler<RollenZuweisenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new RollenZuweisenBefehl(http.User.KontoId(), new KontoId(kontoId), daten), ct)).AlsAntwort())
            .WithName("RollenZuweisen")
            .WithSummary("Rollen eines Mitglieds setzen (BE-02, BE-04).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapPost("/mitglieder/{kontoId:guid}/passwort", async (Guid kontoId, PasswortZuruecksetzenAnfrage daten, HttpContext http, IHandler<PasswortZuruecksetzenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new PasswortZuruecksetzenBefehl(http.User.KontoId(), new KontoId(kontoId), daten), ct)).AlsAntwort())
            .WithName("PasswortZuruecksetzen")
            .WithSummary("Vorläufiges Passwort setzen; beim nächsten Anmelden ist ein eigenes nötig (KO-03).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapDelete("/mitglieder/{kontoId:guid}/zwei-faktor", async (Guid kontoId, HttpContext http, IHandler<ZweiFaktorZuruecksetzenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new ZweiFaktorZuruecksetzenBefehl(http.User.KontoId(), new KontoId(kontoId)), ct)).AlsAntwort())
            .WithName("ZweiFaktorZuruecksetzen")
            .WithSummary("Zwei-Faktor-Anmeldung eines Mitglieds ausschalten, z. B. bei verlorenem Handy.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapPost("/mitglieder/{kontoId:guid}/deaktivieren", async (Guid kontoId, HttpContext http, IHandler<MitgliedAktivSetzenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new MitgliedAktivSetzenBefehl(http.User.KontoId(), new KontoId(kontoId), Aktiv: false), ct)).AlsAntwort())
            .WithName("MitgliedDeaktivieren")
            .WithSummary("Person deaktivieren (BE-06): kein Zugriff mehr auf die Organisation, Daten bleiben.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapPost("/mitglieder/{kontoId:guid}/reaktivieren", async (Guid kontoId, HttpContext http, IHandler<MitgliedAktivSetzenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new MitgliedAktivSetzenBefehl(http.User.KontoId(), new KontoId(kontoId), Aktiv: true), ct)).AlsAntwort())
            .WithName("MitgliedReaktivieren")
            .WithSummary("Deaktivierte Person wieder aktivieren (BE-06).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapDelete("/mitglieder/{kontoId:guid}", async (Guid kontoId, HttpContext http, IHandler<MitgliedEntfernenBefehl, MitgliedEntferntDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MitgliedEntfernenBefehl(http.User.KontoId(), new KontoId(kontoId)), ct)).AlsAntwort())
            .WithName("MitgliedEntfernen")
            .WithSummary("Person löschen (BE-07): Einladungen und Konten ohne Anmeldung, alle übrigen nur mit «Endgültig löschen» (BE-13).")
            .Produces<MitgliedEntferntDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapGet("/personen", async (IMitgliederVerzeichnis verzeichnis, CancellationToken ct) =>
                TypedResults.Ok(await verzeichnis.ImMandantAsync(ct)))
            .WithName("PersonenAbfragen")
            .WithSummary("Namen und Status aller Personen der Organisation, für Auswahllisten und Farbpunkte.")
            .Produces<IReadOnlyList<MitgliedKurz>>()
            .RequireAuthorization(Policies.Mitglied);

        gruppe.MapGet("/richtlinie", async (IHandler<RichtlinieAbfrage, RichtlinieDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RichtlinieAbfrage(), ct)).AlsAntwort())
            .WithName("RichtlinieAbfragen")
            .WithSummary("Passwortregeln und Zwei-Faktor-Pflicht der Organisation.")
            .Produces<RichtlinieDto>()
            .RequireAuthorization(benutzer);

        gruppe.MapPut("/richtlinie", async (RichtlinieDto daten, HttpContext http, IHandler<RichtlinieSpeichernBefehl, RichtlinieDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RichtlinieSpeichernBefehl(http.User.KontoId(), daten), ct)).AlsAntwort())
            .WithName("RichtlinieSpeichern")
            .WithSummary("Passwortregeln und Zwei-Faktor-Pflicht speichern.")
            .Produces<RichtlinieDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(benutzer);

        gruppe.MapPut("/mitglieder/{kontoId:guid}/telefon", async (Guid kontoId, TelefonAnfrage daten, HttpContext http, IHandler<MitgliedTelefonSetzenBefehl, TelefonDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MitgliedTelefonSetzenBefehl(http.User.KontoId(), new KontoId(kontoId), daten), ct)).AlsAntwort())
            .WithName("MitgliedTelefonSetzen")
            .WithSummary("Telefonnummer einer Person für den Direktanruf setzen (EK-10).")
            .Produces<TelefonDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(benutzer);

        gruppe.MapGet("/mein-telefon", async (HttpContext http, IHandler<MeinTelefonAbfrage, TelefonDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MeinTelefonAbfrage(http.User.KontoId()), ct)).AlsAntwort())
            .WithName("MeinTelefonAbfragen")
            .WithSummary("Eigene Telefonnummer für den Direktanruf und ob sie selbst gepflegt werden darf.")
            .Produces<TelefonDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.Mitglied);

        gruppe.MapPut("/mein-telefon", async (TelefonAnfrage daten, HttpContext http, IHandler<MeinTelefonSetzenBefehl, TelefonDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MeinTelefonSetzenBefehl(http.User.KontoId(), daten), ct)).AlsAntwort())
            .WithName("MeinTelefonSetzen")
            .WithSummary("Eigene Telefonnummer setzen; nur wenn die Organisation das erlaubt.")
            .Produces<TelefonDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.Mitglied);

        var einsatzEinstellen = Policies.Recht(Rechte.EinsatzEinstellen);
        gruppe.MapGet("/direktanruf", async (IHandler<DirektanrufAbfrage, DirektanrufDto> handler, CancellationToken ct) =>
                (await handler.Handle(new DirektanrufAbfrage(), ct)).AlsAntwort())
            .WithName("DirektanrufAbfragen")
            .WithSummary("Einstellung Direktanruf: Nummern anzeigen, Anrufen, selbst pflegen, nur Einsatzleitung (EK-10).")
            .Produces<DirektanrufDto>()
            .RequireAuthorization(einsatzEinstellen);

        gruppe.MapPut("/direktanruf", async (DirektanrufDto daten, IHandler<DirektanrufSpeichernBefehl, DirektanrufDto> handler, CancellationToken ct) =>
                (await handler.Handle(new DirektanrufSpeichernBefehl(daten), ct)).AlsAntwort())
            .WithName("DirektanrufSpeichern")
            .WithSummary("Einstellung Direktanruf speichern.")
            .Produces<DirektanrufDto>()
            .RequireAuthorization(einsatzEinstellen);

        return app;
    }
}

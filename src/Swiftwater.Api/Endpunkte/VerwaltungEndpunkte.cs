using Microsoft.AspNetCore.Mvc;
using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Application.Ausbildung;
using Swiftwater.Organisation.Application.Datenschutz;
using Swiftwater.Organisation.Application.Einstellungen;
using Swiftwater.Organisation.Application.Gruppen;
using Swiftwater.Organisation.Application.Verfuegbarkeit;
using Swiftwater.Organisation.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Einsatzgruppen, Verfügbarkeit, Ausbildung, Einstellungen und Applikationslog einer Organisation (Etappe 2).</summary>
internal static class VerwaltungEndpunkte
{
    public static IEndpointRouteBuilder MapVerwaltungEndpunkte(this IEndpointRouteBuilder app)
    {
        var gruppe = app.MapMandantGruppe().WithTags("Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        var mitglied = Policies.Mitglied;

        MapGruppen(gruppe, mitglied);
        MapVerfuegbarkeit(gruppe, mitglied);
        MapAusbildung(gruppe, mitglied);
        MapEinstellungen(gruppe, mitglied);
        return app;
    }

    private static void MapGruppen(RouteGroupBuilder gruppe, string mitglied)
    {
        var verwalten = Policies.Recht(Rechte.EinsatzgruppenVerwalten);

        gruppe.MapGet("/gruppen", async (IHandler<GruppenAbfrage, IReadOnlyList<GruppeDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new GruppenAbfrage(), ct)).AlsAntwort())
            .WithName("GruppenAbfragen")
            .WithSummary("Einsatzgruppen mit Farbe und Mitgliedern (EI-13).")
            .Produces<IReadOnlyList<GruppeDto>>()
            .RequireAuthorization(mitglied);

        gruppe.MapPost("/gruppen", async (GruppeSpeichernAnfrage daten, HttpContext http, IHandler<GruppeSpeichernBefehl, GruppeDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GruppeSpeichernBefehl(http.User.KontoId().Wert, null, daten), ct)).AlsAntwort())
            .WithName("GruppeAnlegen")
            .WithSummary("Neue Einsatzgruppe; ohne Farbe erhält sie eine noch nicht verwendete.")
            .Produces<GruppeDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(verwalten);

        gruppe.MapPut("/gruppen/{id:guid}", async (Guid id, GruppeSpeichernAnfrage daten, HttpContext http, IHandler<GruppeSpeichernBefehl, GruppeDto> handler, CancellationToken ct) =>
                (await handler.Handle(new GruppeSpeichernBefehl(http.User.KontoId().Wert, id, daten), ct)).AlsAntwort())
            .WithName("GruppeAendern")
            .WithSummary("Einsatzgruppe ändern, deaktivieren oder reaktivieren.")
            .Produces<GruppeDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(verwalten);

        gruppe.MapDelete("/gruppen/{id:guid}", async (Guid id, HttpContext http, IHandler<GruppeEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new GruppeEntfernenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort())
            .WithName("GruppeEntfernen")
            .WithSummary("Einsatzgruppe löschen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);
    }

    private static void MapVerfuegbarkeit(RouteGroupBuilder gruppe, string mitglied)
    {
        var verwalten = Policies.Recht(Rechte.AbwesenheitenVerwalten);

        gruppe.MapGet("/ich/verfuegbarkeit", async (HttpContext http, IHandler<MeineVerfuegbarkeitAbfrage, MeineVerfuegbarkeitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MeineVerfuegbarkeitAbfrage(http.User.KontoId().Wert), ct)).AlsAntwort())
            .WithName("MeineVerfuegbarkeitAbfragen")
            .WithSummary("Eigener Stand der Einsatzfähigkeit, Abwesenheiten und Regeln (EI-19, EI-38).")
            .Produces<MeineVerfuegbarkeitDto>()
            .RequireAuthorization(mitglied);

        gruppe.MapPost("/ich/abwesenheiten", async (AbwesenheitSpeichernAnfrage daten, HttpContext http, IHandler<AbwesenheitSpeichernBefehl, AbwesenheitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AbwesenheitSpeichernBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, null, daten), ct)).AlsAntwort())
            .WithName("MeineAbwesenheitErfassen")
            .WithSummary("Sich abwesend melden oder die Einsatzfähigkeit aussetzen, in allen oder gewählten Organisationen.")
            .Produces<AbwesenheitDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(mitglied);

        gruppe.MapPut("/ich/abwesenheiten/{id:guid}", async (Guid id, AbwesenheitSpeichernAnfrage daten, HttpContext http, IHandler<AbwesenheitSpeichernBefehl, AbwesenheitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AbwesenheitSpeichernBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, id, daten), ct)).AlsAntwort())
            .WithName("MeineAbwesenheitAendern")
            .WithSummary("Eigene Abwesenheit ändern.")
            .Produces<AbwesenheitDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(mitglied);

        gruppe.MapPost("/ich/abwesenheiten/{id:guid}/beenden", async (Guid id, HttpContext http, IHandler<AbwesenheitBeendenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new AbwesenheitBeendenBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, id), ct)).AlsAntwort())
            .WithName("MeineAbwesenheitBeenden")
            .WithSummary("Eigene Abwesenheit jetzt beenden; eine künftige wird gelöscht.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(mitglied);

        gruppe.MapPost("/ich/regeln", async (RegelSpeichernAnfrage daten, HttpContext http, IHandler<RegelSpeichernBefehl, RegelDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RegelSpeichernBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, null, daten), ct)).AlsAntwort())
            .WithName("MeineRegelErfassen")
            .WithSummary("Regelmässige Einsatzzeit erfassen (EI-38), höchstens 20.")
            .Produces<RegelDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(mitglied);

        gruppe.MapPut("/ich/regeln/{id:guid}", async (Guid id, RegelSpeichernAnfrage daten, HttpContext http, IHandler<RegelSpeichernBefehl, RegelDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RegelSpeichernBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, id, daten), ct)).AlsAntwort())
            .WithName("MeineRegelAendern")
            .WithSummary("Eigene Regel ändern.")
            .Produces<RegelDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(mitglied);

        gruppe.MapDelete("/ich/regeln/{id:guid}", async (Guid id, HttpContext http, IHandler<RegelEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new RegelEntfernenBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, id), ct)).AlsAntwort())
            .WithName("MeineRegelEntfernen")
            .WithSummary("Eigene Regel entfernen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(mitglied);

        gruppe.MapGet("/kalender", async ([FromQuery] DateOnly von, [FromQuery] DateOnly bis, [FromQuery] bool? alle, HttpContext http, IHandler<KalenderAbfrage, IReadOnlyList<KalenderEintragDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new KalenderAbfrage(http.User.KontoId().Wert, von, bis, alle ?? false), ct)).AlsAntwort())
            .WithName("KalenderAbfragen")
            .WithSummary("Terminliche Angaben (EI-40): eigene Abwesenheiten, Einsatzzeiten und ablaufende Ausbildungen; mit alle=true und Recht alle Abwesenheiten.")
            .Produces<IReadOnlyList<KalenderEintragDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(mitglied);

        gruppe.MapGet("/verfuegbarkeit", async (HttpContext http, IHandler<VerfuegbarkeitAbfrage, VerfuegbarkeitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new VerfuegbarkeitAbfrage(http.User.KontoId().Wert), ct)).AlsAntwort())
            .WithName("VerfuegbarkeitAbfragen")
            .WithSummary("Stand, Abwesenheiten und Regeln aller Personen (EI-20, EI-39).")
            .Produces<VerfuegbarkeitDto>()
            .RequireAuthorization(verwalten);

        gruppe.MapPost("/personen/{kontoId:guid}/abwesenheiten", async (Guid kontoId, AbwesenheitSpeichernAnfrage daten, HttpContext http, IHandler<AbwesenheitSpeichernBefehl, AbwesenheitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AbwesenheitSpeichernBefehl(http.User.KontoId().Wert, kontoId, true, null, daten), ct)).AlsAntwort())
            .WithName("AbwesenheitErfassen")
            .WithSummary("Abwesenheit einer Person erfassen; gilt nur in dieser Organisation (EI-20).")
            .Produces<AbwesenheitDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapPut("/personen/{kontoId:guid}/abwesenheiten/{id:guid}", async (Guid kontoId, Guid id, AbwesenheitSpeichernAnfrage daten, HttpContext http, IHandler<AbwesenheitSpeichernBefehl, AbwesenheitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AbwesenheitSpeichernBefehl(http.User.KontoId().Wert, kontoId, true, id, daten), ct)).AlsAntwort())
            .WithName("AbwesenheitAendern")
            .WithSummary("Abwesenheit ändern; nur solche, die ausschliesslich in dieser Organisation gelten.")
            .Produces<AbwesenheitDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapPost("/personen/{kontoId:guid}/abwesenheiten/{id:guid}/beenden", async (Guid kontoId, Guid id, HttpContext http, IHandler<AbwesenheitBeendenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new AbwesenheitBeendenBefehl(http.User.KontoId().Wert, kontoId, true, id), ct)).AlsAntwort())
            .WithName("AbwesenheitBeenden")
            .WithSummary("Abwesenheit beenden bzw. eine künftige löschen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapPost("/personen/{kontoId:guid}/regeln", async (Guid kontoId, RegelSpeichernAnfrage daten, HttpContext http, IHandler<RegelSpeichernBefehl, RegelDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RegelSpeichernBefehl(http.User.KontoId().Wert, kontoId, true, null, daten), ct)).AlsAntwort())
            .WithName("RegelErfassen")
            .WithSummary("Regel einer Person erfassen; gilt nur in dieser Organisation (EI-39).")
            .Produces<RegelDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapPut("/personen/{kontoId:guid}/regeln/{id:guid}", async (Guid kontoId, Guid id, RegelSpeichernAnfrage daten, HttpContext http, IHandler<RegelSpeichernBefehl, RegelDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RegelSpeichernBefehl(http.User.KontoId().Wert, kontoId, true, id, daten), ct)).AlsAntwort())
            .WithName("RegelAendern")
            .WithSummary("Regel ändern; nur solche, die ausschliesslich in dieser Organisation gelten.")
            .Produces<RegelDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapDelete("/personen/{kontoId:guid}/regeln/{id:guid}", async (Guid kontoId, Guid id, HttpContext http, IHandler<RegelEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new RegelEntfernenBefehl(http.User.KontoId().Wert, kontoId, true, id), ct)).AlsAntwort())
            .WithName("RegelEntfernen")
            .WithSummary("Regel einer Person entfernen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);
    }

    private static void MapAusbildung(RouteGroupBuilder gruppe, string mitglied)
    {
        var verwalten = Policies.Recht(Rechte.AusbildungVerwalten);

        gruppe.MapGet("/ich/ausbildung", async (HttpContext http, IHandler<MeineAusbildungAbfrage, MeineAusbildungDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MeineAusbildungAbfrage(http.User.KontoId().Wert), ct)).AlsAntwort())
            .WithName("MeineAusbildungAbfragen")
            .WithSummary("Eigene Ausbildungen mit Stand je Fähigkeit (AU-04).")
            .Produces<MeineAusbildungDto>()
            .RequireAuthorization(mitglied);

        gruppe.MapPost("/ich/ausbildung", async (AusbildungErfassenAnfrage daten, HttpContext http, IHandler<AusbildungErfassenBefehl, AusbildungDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AusbildungErfassenBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, daten), ct)).AlsAntwort())
            .WithName("MeineAusbildungErfassen")
            .WithSummary("Eigene Ausbildung erfassen, sofern die Fähigkeit das erlaubt (AU-02).")
            .Produces<AusbildungDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(mitglied);

        gruppe.MapDelete("/ich/ausbildung/{id:guid}", async (Guid id, HttpContext http, IHandler<AusbildungEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new AusbildungEntfernenBefehl(http.User.KontoId().Wert, http.User.KontoId().Wert, false, id), ct)).AlsAntwort())
            .WithName("MeineAusbildungEntfernen")
            .WithSummary("Selbst erfasste Ausbildung entfernen (AU-02).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(mitglied);

        gruppe.MapGet("/faehigkeiten", async (IHandler<FaehigkeitenAbfrage, IReadOnlyList<FaehigkeitDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new FaehigkeitenAbfrage(), ct)).AlsAntwort())
            .WithName("FaehigkeitenAbfragen")
            .WithSummary("Katalog der Fähigkeiten (AU-01).")
            .Produces<IReadOnlyList<FaehigkeitDto>>()
            .RequireAuthorization(verwalten);

        gruppe.MapPost("/faehigkeiten", async (FaehigkeitSpeichernAnfrage daten, HttpContext http, IHandler<FaehigkeitSpeichernBefehl, FaehigkeitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new FaehigkeitSpeichernBefehl(http.User.KontoId().Wert, null, daten), ct)).AlsAntwort())
            .WithName("FaehigkeitAnlegen")
            .WithSummary("Neue Fähigkeit.")
            .Produces<FaehigkeitDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(verwalten);

        gruppe.MapPut("/faehigkeiten/{id:guid}", async (Guid id, FaehigkeitSpeichernAnfrage daten, HttpContext http, IHandler<FaehigkeitSpeichernBefehl, FaehigkeitDto> handler, CancellationToken ct) =>
                (await handler.Handle(new FaehigkeitSpeichernBefehl(http.User.KontoId().Wert, id, daten), ct)).AlsAntwort())
            .WithName("FaehigkeitAendern")
            .WithSummary("Fähigkeit ändern, deaktivieren oder reaktivieren.")
            .Produces<FaehigkeitDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapDelete("/faehigkeiten/{id:guid}", async (Guid id, HttpContext http, IHandler<FaehigkeitEntfernenBefehl, EntferntDto> handler, CancellationToken ct) =>
                (await handler.Handle(new FaehigkeitEntfernenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort())
            .WithName("FaehigkeitEntfernen")
            .WithSummary("Fähigkeit löschen; mit erfassten Ausbildungen deaktiviert, ausser mit «Endgültig löschen» (BE-13).")
            .Produces<EntferntDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapGet("/ausbildung", async (IHandler<AusbildungUebersichtAbfrage, AusbildungUebersichtDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AusbildungUebersichtAbfrage(), ct)).AlsAntwort())
            .WithName("AusbildungUebersichtAbfragen")
            .WithSummary("Übersicht Personen × Fähigkeiten mit Stand (AU-05).")
            .Produces<AusbildungUebersichtDto>()
            .RequireAuthorization(verwalten);

        gruppe.MapPost("/personen/{kontoId:guid}/ausbildung", async (Guid kontoId, AusbildungErfassenAnfrage daten, HttpContext http, IHandler<AusbildungErfassenBefehl, AusbildungDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AusbildungErfassenBefehl(http.User.KontoId().Wert, kontoId, true, daten), ct)).AlsAntwort())
            .WithName("AusbildungErfassen")
            .WithSummary("Ausbildung einer Person erfassen (AU-02).")
            .Produces<AusbildungDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);

        gruppe.MapDelete("/personen/{kontoId:guid}/ausbildung/{id:guid}", async (Guid kontoId, Guid id, HttpContext http, IHandler<AusbildungEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new AusbildungEntfernenBefehl(http.User.KontoId().Wert, kontoId, true, id), ct)).AlsAntwort())
            .WithName("AusbildungEntfernen")
            .WithSummary("Ausbildung einer Person entfernen (AU-02).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(verwalten);
    }

    private static void MapEinstellungen(RouteGroupBuilder gruppe, string mitglied)
    {
        gruppe.MapGet("/einstellungen", async (IHandler<EinstellungenAbfrage, EinstellungenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinstellungenAbfrage(), ct)).AlsAntwort())
            .WithName("EinstellungenAbfragen")
            .WithSummary("Vorgabesprache, Einheit der Geschwindigkeiten und Frist des Applikationslogs.")
            .Produces<EinstellungenDto>()
            .RequireAuthorization(mitglied);

        gruppe.MapPut("/einstellungen", async (EinstellungenDto daten, HttpContext http, IHandler<EinstellungenSpeichernBefehl, EinstellungenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinstellungenSpeichernBefehl(http.User.KontoId().Wert, daten), ct)).AlsAntwort())
            .WithName("EinstellungenSpeichern")
            .WithSummary("Einstellungen speichern (ML-03, KO-09, VW-07).")
            .Produces<EinstellungenDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(Policies.Recht(Rechte.FunktionenEinstellen));

        gruppe.MapGet("/applog", async ([FromQuery] long? vor, [FromQuery] string? stufe, [FromQuery] string? suche, IHandler<ApplogAbfrage, ApplogDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ApplogAbfrage(vor, stufe, suche), ct)).AlsAntwort())
            .WithName("ApplogAbfragen")
            .WithSummary("Applikationslog, neuste zuerst, je 200 Einträge (VW-06).")
            .Produces<ApplogDto>()
            .RequireAuthorization(Policies.Recht(Rechte.ApplikationslogEinsehen));

        gruppe.MapGet("/verwaltung/rechtliches", async (IHandler<RechtlichesAbfrage, RechtlichesDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RechtlichesAbfrage(), ct)).AlsAntwort())
            .WithName("RechtlichesAbfragen")
            .WithSummary("Angaben für Impressum und Datenschutz und Logo der Organisation (RC-05).")
            .Produces<RechtlichesDto>()
            .RequireAuthorization(Policies.Recht(Rechte.ImpressumEinstellen));

        gruppe.MapPut("/verwaltung/rechtliches", async (RechtlichesDto daten, HttpContext http, IHandler<RechtlichesSpeichernBefehl, RechtlichesDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RechtlichesSpeichernBefehl(http.User.KontoId().Wert, daten), ct)).AlsAntwort())
            .WithName("RechtlichesSpeichern")
            .WithSummary("Angaben für Impressum und Datenschutz speichern (RC-05, RC-06).")
            .Produces<RechtlichesDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(Policies.Recht(Rechte.ImpressumEinstellen));

        gruppe.MapGet("/rechtliches", async (IHandler<RechtlicheSeiteAbfrage, RechtlicheSeiteDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RechtlicheSeiteAbfrage(), ct)).AlsAntwort())
            .WithName("RechtlicheSeiteAbfragen")
            .WithSummary("Impressum, Lizenzen und Datenschutz der Organisation mit den Datenquellen gemäss den Einstellungen; ohne Anmeldung (RC-01 bis RC-04).")
            .Produces<RechtlicheSeiteDto>()
            .AllowAnonymous();

        gruppe.MapPost("/verwaltung/datenschutz/personen/{kontoId:guid}/auszug", async (Guid kontoId, string format, HttpContext http, IHandler<DatenschutzauszugBefehl, Exportdownload> handler, CancellationToken ct) =>
                Download(await handler.Handle(new DatenschutzauszugBefehl(http.User.KontoId().Wert, kontoId, format), ct)))
            .WithName("DatenschutzauszugErstellen")
            .WithSummary("Datenschutzauszug einer Person als PDF oder ZIP (JSON, CSV, Standorte als GeoJSON, Profilbild, eigene Aufnahmen); format = pdf | zip (RC-07).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf", "application/zip")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.Recht(Rechte.DatenschutzauszugErstellen));

        gruppe.MapPost("/verwaltung/datenschutz/export", async (string format, bool? dateien, HttpContext http, IHandler<DatenexportBefehl, Exportdownload> handler, CancellationToken ct) =>
                Download(await handler.Handle(new DatenexportBefehl(http.User.KontoId().Wert, format, dateien ?? false), ct)))
            .WithName("DatenexportErstellen")
            .WithSummary("Datenexport der Organisation als ZIP (je Tabelle JSON und CSV, optional Dateien) oder Übersicht als PDF; ohne Passwörter, Schlüssel und Token (RC-08).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf", "application/zip")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(Policies.Recht(Rechte.DatenexportErstellen));

        gruppe.MapGet("/verwaltung/datenschutz/verlauf", async (IHandler<DatenschutzverlaufAbfrage, IReadOnlyList<DatenschutzauszugDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new DatenschutzverlaufAbfrage(), ct)).AlsAntwort())
            .WithName("DatenschutzverlaufAbfragen")
            .WithSummary("Verlauf der Datenschutzauszüge und Datenexporte, höchstens 200 Einträge (RC-09).")
            .Produces<IReadOnlyList<DatenschutzauszugDto>>()
            .RequireAuthorization(Policies.Recht(Rechte.DatenschutzauszugErstellen, Rechte.DatenexportErstellen));

        gruppe.MapGet("/verwaltung/einsaetze/{einsatzId:guid}/archiv", async (Guid einsatzId, IHandler<EinsatzarchivInfoAbfrage, EinsatzarchivInfoDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinsatzarchivInfoAbfrage(einsatzId), ct)).AlsAntwort())
            .WithName("EinsatzarchivInfoAbfragen")
            .WithSummary("Ob der Einsatz anonymisiert ist und ob eine Sicherung vor dem Anonymisieren besteht (LO-22).")
            .Produces<EinsatzarchivInfoDto>()
            .RequireAuthorization(Policies.Recht(Rechte.ArchivExportieren));

        gruppe.MapPost("/verwaltung/einsaetze/{einsatzId:guid}/archiv", async (Guid einsatzId, string quelle, bool? anonym, string? sprache, HttpContext http, IHandler<EinsatzarchivBefehl, Exportdownload> handler, CancellationToken ct) =>
                Download(await handler.Handle(new EinsatzarchivBefehl(http.User.KontoId().Wert, einsatzId, quelle, anonym ?? false, sprache), ct)))
            .WithName("EinsatzarchivErstellen")
            .WithSummary("Einsatzarchiv eines beendeten Einsatzes als ZIP: Daten aller Module (JSON, CSV), Einsatzlog, Nachrichten und After Action Review (PDF, CSV), Standorte (GeoJSON, GPX), Dateien, Prüfsummen; quelle = aktuell | sicherung, optional anonym (LO-22).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/zip")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(Policies.Recht(Rechte.ArchivExportieren));
    }

    private static IResult Download(Result<Exportdownload> r) =>
        r.IstErfolg ? TypedResults.File(r.Wert.Daten, r.Wert.Inhaltstyp, r.Wert.Dateiname) : ResultAntworten.AlsProblem(r.Fehler);
}

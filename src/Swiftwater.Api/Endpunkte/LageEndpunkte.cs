using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Lage.Application;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Lage im Einsatz, feste Standorte und Einstellungen der Lage (Etappe 5).</summary>
internal static class LageEndpunkte
{
    public static IEndpointRouteBuilder MapLageEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var g = mandant.MapGroup(string.Empty).WithTags("Lage")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        // ---------- Lage im Einsatz ----------
        Doku<LagebildDto>(g.MapGet("/einsaetze/{id:guid}/lagebild", async (Guid id, HttpContext http, IHandler<LagebildAbfrage, LagebildDto> h, CancellationToken ct) =>
                (await h.Handle(new LagebildAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "LagebildAbfragen", "PLS, Rettling-PLS, Fliessgeschwindigkeit, Flusssperren, Markierungen, Stand der abgesuchten Strecken und Einstellungen der Karte.");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/pls", async (Guid id, PlsAnfrage daten, HttpContext http, IHandler<PlsSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PlsSetzenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "PlsSetzen", "Point Last Seen setzen oder verschieben, mit Zeit (ohne = Alarmzeit) (SG-01 bis SG-03); nur Einsatzleitung.");

        Doku<Erledigt>(g.MapDelete("/einsaetze/{id:guid}/pls", async (Guid id, HttpContext http, IHandler<PlsEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PlsEntfernenBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "PlsEntfernen", "Point Last Seen entfernen; nur Einsatzleitung.");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/rettlinge/{rettlingId:guid}/pls", async (Guid id, Guid rettlingId, PlsAnfrage daten, HttpContext http, IHandler<RettlingPlsSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new RettlingPlsSetzenBefehl(Akteur(http), id, rettlingId, daten), ct)).AlsAntwort()),
            "RettlingPlsSetzen", "Eigener PLS eines Rettlings (Funktion «Rettlinge»); alle Teilnehmenden.");

        Doku<Erledigt>(g.MapDelete("/einsaetze/{id:guid}/rettlinge/{rettlingId:guid}/pls", async (Guid id, Guid rettlingId, HttpContext http, IHandler<RettlingPlsEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new RettlingPlsEntfernenBefehl(Akteur(http), id, rettlingId), ct)).AlsAntwort()),
            "RettlingPlsEntfernen", "PLS eines Rettlings entfernen.");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/fliessgeschwindigkeit", async (Guid id, FliessgeschwindigkeitAnfrage daten, HttpContext http, IHandler<FliessgeschwindigkeitBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FliessgeschwindigkeitBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "FliessgeschwindigkeitSetzen", "Fliessgeschwindigkeit in m/s (0 bis 15) mit Quelle, z. B. Messstation (SG-04); alle Teilnehmenden.");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/flusssperren", async (Guid id, FlusssperrenAnfrage daten, HttpContext http, IHandler<FlusssperrenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FlusssperrenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "FlusssperrenSetzen", "Flusssperren für das Suchgebiet ein-/ausschalten oder einzelne Sperren ausnehmen (SG-18); nur Einsatzleitung.");

        Doku<MarkierungDto>(g.MapPost("/einsaetze/{id:guid}/markierungen", async (Guid id, MarkierungAnfrage daten, HttpContext http, IHandler<MarkierungSetzenBefehl, MarkierungDto> h, CancellationToken ct) =>
                (await h.Handle(new MarkierungSetzenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "MarkierungSetzen", "Markierung als Punkt mit Symbol, Linie oder Bereich (MB-01, MB-12, MB-13); nur Einsatzleitung.");

        Doku<Erledigt>(g.MapDelete("/einsaetze/{id:guid}/markierungen/{markierungId:guid}", async (Guid id, Guid markierungId, HttpContext http, IHandler<MarkierungEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MarkierungEntfernenBefehl(Akteur(http), id, markierungId), ct)).AlsAntwort()),
            "MarkierungEntfernen", "Markierung entfernen; nur Einsatzleitung.");

        Doku<AbsucheDto>(g.MapGet("/einsaetze/{id:guid}/absuche", async (Guid id, DateTimeOffset? seit, HttpContext http, IHandler<AbsucheAbfrage, AbsucheDto> h, CancellationToken ct) =>
                (await h.Handle(new AbsucheAbfrage(Akteur(http), id, seit), ct)).AlsAntwort()),
            "AbsucheAbfragen", "Besuchte Rasterzellen und von Hand markierte Abschnitte, optional nur seit einer Zeit (SG-20, SG-22).");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/absuche", async (Guid id, AbschnitteAnfrage daten, HttpContext http, IHandler<AbschnitteBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new AbschnitteBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "AbschnitteMarkieren", "Abschnitte des Gewässernetzes («Weg:Index») als abgesucht bzw. nicht abgesucht markieren (SG-22); nur Einsatzleitung.");

        // ---------- Karte ohne Einsatz ----------
        Doku<FesteStandorteDto>(g.MapGet("/lage/standorte", async (IHandler<FesteStandorteAbfrage, FesteStandorteDto> h, CancellationToken ct) =>
                (await h.Handle(new FesteStandorteAbfrage(false), ct)).AlsAntwort()),
            "FesteStandorteAbfragen", "Aktive feste Standorte mit Kategorien und Eigenschaften, auch ohne Einsatz (MB-05).");

        Doku<LageeinstellungenDto>(g.MapGet("/lage/einstellungen", async (Guid? einsatztyp, IHandler<LageeinstellungenAbfrage, LageeinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new LageeinstellungenAbfrage(einsatztyp), ct)).AlsAntwort()),
            "LageeinstellungenAbfragen", "Kartenanbieter, Symbole, Koordinatensystem und Navigation für die Karte, optional für einen Einsatztyp.");

        // ---------- Verwaltung ----------
        var karte = Policies.Recht(Rechte.KarteEinstellen);
        var geo = Policies.Recht(Rechte.GeodatenAbgleichen);
        // ---------- Öffentliche Ansicht (ohne Anmeldung, mit Token) ----------
        var oeffentlich = mandant.MapGroup("/oeffentlich/{token}").WithTags("Oeffentlich").AllowAnonymous()
            .ProducesProblem(StatusCodes.Status404NotFound);

        oeffentlich.MapGet("/lagebild", async (string token, IHandler<OeffentlichesLagebildAbfrage, OeffentlichesLagebildDto> h, CancellationToken ct) =>
                (await h.Handle(new OeffentlichesLagebildAbfrage(token), ct)).AlsAntwort())
            .WithName("OeffentlichesLagebildAbfragen")
            .WithSummary("Lagebild der öffentlichen Ansicht mit den wirksamen Flusssperren ohne Namen (OE-02).")
            .Produces<OeffentlichesLagebildDto>();

        oeffentlich.MapGet("/gewaessernetz", async (string token, double radius, double breite, double laenge, IHandler<OeffentlichesGewaessernetzAbfrage, GewaessernetzDto> h, CancellationToken ct) =>
                (await h.Handle(new OeffentlichesGewaessernetzAbfrage(token, radius, breite, laenge), ct)).AlsAntwort())
            .WithName("OeffentlichesGewaessernetzAbfragen")
            .WithSummary("Gewässernetz um einen PLS des laufenden Einsatzes für das Suchgebiet der öffentlichen Ansicht (OE-02).")
            .Produces<GewaessernetzDto>();

        var v = mandant.MapGroup("/verwaltung").WithTags("Lage-Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        Doku<FesteStandorteDto>(v.MapGet("/standorte", async (IHandler<FesteStandorteAbfrage, FesteStandorteDto> h, CancellationToken ct) =>
                (await h.Handle(new FesteStandorteAbfrage(true), ct)).AlsAntwort()),
            "StandorteVerwalten", "Alle festen Standorte mit Verknüpfung zu den Geodaten (MB-05 bis MB-11, MB-17).")
            .RequireAuthorization(Policies.Recht(Rechte.KarteEinstellen, Rechte.GeodatenAbgleichen));

        Doku<FesterStandortDto>(v.MapPost("/standorte", async (FesterStandortAnfrage daten, IHandler<StandortAnlegenBefehl, FesterStandortDto> h, CancellationToken ct) =>
                (await h.Handle(new StandortAnlegenBefehl(daten), ct)).AlsAntwort()),
            "StandortAnlegen", "Festen Standort als Punkt, Linie oder Bereich anlegen.").RequireAuthorization(karte);

        Doku<FesterStandortDto>(v.MapPut("/standorte/{id:guid}", async (Guid id, FesterStandortAnfrage daten, IHandler<StandortAendernBefehl, FesterStandortDto> h, CancellationToken ct) =>
                (await h.Handle(new StandortAendernBefehl(id, daten), ct)).AlsAntwort()),
            "StandortAendern", "Festen Standort ändern; ohne Navigationspunkte bleiben diese unverändert.").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapDelete("/standorte/{id:guid}", async (Guid id, IHandler<StandortLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new StandortLoeschenBefehl(id), ct)).AlsAntwort()),
            "StandortLoeschen", "Festen Standort löschen.").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapPost("/standorte/{id:guid}/verschieben", async (Guid id, VerschiebenAnfrage daten, IHandler<StandortVerschiebenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new StandortVerschiebenBefehl(id, daten.Richtung), ct)).AlsAntwort()),
            "StandortVerschieben", "Standort in seiner Kategorie um eine Stelle verschieben.").RequireAuthorization(karte);

        Doku<FesterStandortDto>(v.MapPost("/standorte/uebernehmen", async (UebernehmenAnfrage daten, IHandler<StandortUebernehmenBefehl, FesterStandortDto> h, CancellationToken ct) =>
                (await h.Handle(new StandortUebernehmenBefehl(daten), ct)).AlsAntwort()),
            "StandortUebernehmen", "Objekte am Gewässer als festen Standort übernehmen, mehrere zusammengefasst (MB-16).").RequireAuthorization(geo);

        Doku<FesterStandortDto>(v.MapPost("/standorte/{id:guid}/quelle", async (Guid id, QuelleAnfrage daten, IHandler<StandortQuelleBefehl, FesterStandortDto> h, CancellationToken ct) =>
                (await h.Handle(new StandortQuelleBefehl(id, daten.Aktion), ct)).AlsAntwort()),
            "StandortQuelle", "Abweichung zur Quelle bestätigen, neuen Stand übernehmen oder Verknüpfung lösen (MB-17).").RequireAuthorization(geo);

        Doku<AbgleichDto>(v.MapPost("/standorte/abgleichen", async (IHandler<StandorteAbgleichenBefehl, AbgleichDto> h, CancellationToken ct) =>
                (await h.Handle(new StandorteAbgleichenBefehl(), ct)).AlsAntwort()),
            "StandorteAbgleichen", "Bis 20 verknüpfte Standorte mit den Geodaten abgleichen, die seit einem Tag nicht geprüft wurden (MB-17).").RequireAuthorization(geo);

        Doku<StandortkategorieDto>(v.MapPost("/standortkategorien", async (StandortkategorieAnfrage daten, IHandler<KategorieAnlegenBefehl, StandortkategorieDto> h, CancellationToken ct) =>
                (await h.Handle(new KategorieAnlegenBefehl(daten), ct)).AlsAntwort()),
            "StandortkategorieAnlegen", "Kategorie fester Standorte anlegen (MB-07).").RequireAuthorization(karte);

        Doku<StandortkategorieDto>(v.MapPut("/standortkategorien/{id:guid}", async (Guid id, StandortkategorieAnfrage daten, IHandler<KategorieAendernBefehl, StandortkategorieDto> h, CancellationToken ct) =>
                (await h.Handle(new KategorieAendernBefehl(id, daten), ct)).AlsAntwort()),
            "StandortkategorieAendern", "Kategorie ändern.").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapDelete("/standortkategorien/{id:guid}", async (Guid id, IHandler<KategorieLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KategorieLoeschenBefehl(id), ct)).AlsAntwort()),
            "StandortkategorieLoeschen", "Kategorie löschen, sofern kein Standort sie verwendet.").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapPost("/standortkategorien/{id:guid}/verschieben", async (Guid id, VerschiebenAnfrage daten, IHandler<KategorieVerschiebenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KategorieVerschiebenBefehl(id, daten.Richtung), ct)).AlsAntwort()),
            "StandortkategorieVerschieben", "Kategorie um eine Stelle verschieben.").RequireAuthorization(karte);

        Doku<StandorteigenschaftDto>(v.MapPost("/standorteigenschaften", async (StandorteigenschaftAnfrage daten, IHandler<EigenschaftAnlegenBefehl, StandorteigenschaftDto> h, CancellationToken ct) =>
                (await h.Handle(new EigenschaftAnlegenBefehl(daten), ct)).AlsAntwort()),
            "StandorteigenschaftAnlegen", "Eigenschaft fester Standorte mit Wirkung (Anzeige, Warnung, Sperre, Schwall) anlegen (MB-09, SG-18).").RequireAuthorization(karte);

        Doku<StandorteigenschaftDto>(v.MapPut("/standorteigenschaften/{id:guid}", async (Guid id, StandorteigenschaftAnfrage daten, IHandler<EigenschaftAendernBefehl, StandorteigenschaftDto> h, CancellationToken ct) =>
                (await h.Handle(new EigenschaftAendernBefehl(id, daten), ct)).AlsAntwort()),
            "StandorteigenschaftAendern", "Eigenschaft ändern.").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapDelete("/standorteigenschaften/{id:guid}", async (Guid id, IHandler<EigenschaftLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new EigenschaftLoeschenBefehl(id), ct)).AlsAntwort()),
            "StandorteigenschaftLoeschen", "Eigenschaft löschen, sofern kein Standort sie verwendet.").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapPost("/standorteigenschaften/{id:guid}/verschieben", async (Guid id, VerschiebenAnfrage daten, IHandler<EigenschaftVerschiebenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new EigenschaftVerschiebenBefehl(id, daten.Richtung), ct)).AlsAntwort()),
            "StandorteigenschaftVerschieben", "Eigenschaft um eine Stelle verschieben.").RequireAuthorization(karte);

        Doku<LageverwaltungDto>(v.MapGet("/lage", async (IHandler<LageverwaltungAbfrage, LageverwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new LageverwaltungAbfrage(), ct)).AlsAntwort()),
            "LageverwaltungAbfragen", "Einstellungen der Karte, der Funktionen und der Objektarten mit Katalogen.")
            .RequireAuthorization(Policies.Recht(Rechte.KarteEinstellen, Rechte.FunktionenEinstellen, Rechte.GeodatenAbgleichen));

        Doku<Erledigt>(v.MapPut("/lage/karte", async (KarteneinstellungenDto daten, IHandler<KarteAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KarteAendernBefehl(daten), ct)).AlsAntwort()),
            "KarteneinstellungenAendern", "Kartenanbieter (auch je Einsatztyp), Koordinatensystem, Symbole (KA-13 bis KA-15, MB-13).").RequireAuthorization(karte);

        Doku<Erledigt>(v.MapPut("/lage/funktionen", async (LagefunktionenDto daten, IHandler<LagefunktionenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new LagefunktionenAendernBefehl(daten), ct)).AlsAntwort()),
            "LagefunktionenAendern", "Navigations-Apps, Vergleichsgeschwindigkeiten, Sichtweite und Verblassen der abgesuchten Strecken.")
            .RequireAuthorization(Policies.Recht(Rechte.FunktionenEinstellen));

        Doku<Erledigt>(v.MapPut("/lage/objektarten", async (IReadOnlyList<ObjektartVorgabeDto> daten, IHandler<ObjektartenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ObjektartenAendernBefehl(daten), ct)).AlsAntwort()),
            "ObjektartenAendern", "Vorgaben je Objektart beim Übernehmen und Anzeige in der Einsatz-App (MB-16).").RequireAuthorization(geo);

        return app;
    }

    private static RouteHandlerBuilder Doku<T>(RouteHandlerBuilder b, string name, string text)
    {
        b.WithName(name).WithSummary(text)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        return typeof(T) == typeof(Erledigt) ? b.Produces(StatusCodes.Status204NoContent) : b.Produces<T>();
    }

    private static Guid Akteur(HttpContext http) => http.User.KontoId().Wert;
}

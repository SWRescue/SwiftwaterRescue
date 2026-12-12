using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Mittel: Helikopter aus offenen ADS-B-Daten (Etappe 6) und Fahrzeuge (Etappe 11k).</summary>
internal static class MittelEndpunkte
{
    public static IEndpointRouteBuilder MapMittelEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var g = mandant.MapGroup(string.Empty).WithTags("Mittel")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<HelikopterDto>(g.MapGet("/einsaetze/{id:guid}/helikopter", async (Guid id, HttpContext http, IHandler<HelikopterAbfrage, HelikopterDto> h, CancellationToken ct) =>
                (await h.Handle(new HelikopterAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "HelikopterAbfragen", "Helikopter in der Relevanzzone des Einsatzes (HE-01, HE-04).");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/helikopter", async (Guid id, HelikopterSchaltenAnfrage daten, HttpContext http, IHandler<HelikopterSchaltenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new HelikopterSchaltenBefehl(Akteur(http), id, daten.An), ct)).AlsAntwort()),
            "HelikopterSchalten", "Helikopter im Einsatz ein- oder ausschalten; nur Einsatzleitung (HE-02).");

        Doku<HelikopterDto>(g.MapGet("/helikopter", async (IHandler<HelikopterUmgebungAbfrage, HelikopterDto> h, CancellationToken ct) =>
                (await h.Handle(new HelikopterUmgebungAbfrage(), ct)).AlsAntwort()),
            "HelikopterUmgebungAbfragen", "Helikopter um die aktiven festen Standorte, ohne Einsatz (HE-05).");

        var v = mandant.MapGroup("/verwaltung").WithTags("Mittel-Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.KarteEinstellen));

        Doku<HelikoptereinstellungenDto>(v.MapGet("/helikopter", async (IHandler<HelikoptereinstellungenAbfrage, HelikoptereinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new HelikoptereinstellungenAbfrage(), ct)).AlsAntwort()),
            "HelikoptereinstellungenAbfragen", "Einstellungen der Helikopter-Anzeige (HE-02, HE-03, HE-05).");

        Doku<Erledigt>(v.MapPut("/helikopter", async (HelikoptereinstellungenDto daten, IHandler<HelikoptereinstellungenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new HelikoptereinstellungenAendernBefehl(daten), ct)).AlsAntwort()),
            "HelikoptereinstellungenAendern", "Einstellungen der Helikopter-Anzeige ändern.");

        Doku<IReadOnlyList<AdsbQuellenstandDto>>(v.MapGet("/helikopter/quellen", async (IHandler<AdsbQuellenstandAbfrage, IReadOnlyList<AdsbQuellenstandDto>> h, CancellationToken ct) =>
                (await h.Handle(new AdsbQuellenstandAbfrage(), ct)).AlsAntwort()),
            "AdsbQuellenAbfragen", "Stand der ADS-B-Quellen.");

        MapFahrzeuge(mandant, g, v);
        return app;
    }

    /// <summary>Fahrzeuge mit BLE-Beacon (FZ-01 bis FZ-15, CL-08, CL-09, BE-12).</summary>
    private static void MapFahrzeuge(RouteGroupBuilder mandant, RouteGroupBuilder g, RouteGroupBuilder v)
    {
        Doku<FahrzeugeDto>(g.MapGet("/einsaetze/{id:guid}/fahrzeuge", async (Guid id, HttpContext http, IHandler<FahrzeugeImEinsatzAbfrage, FahrzeugeDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugeImEinsatzAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "FahrzeugeImEinsatz", "Fahrzeuge im Einsatz gemäss Sichtbarkeit, mit Verbund und Personen im Fahrzeug (FZ-07, FZ-11).");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/fahrzeuge/{fahrzeug:guid}/traeger", async (Guid id, Guid fahrzeug, FahrzeugTraegerAnfrage daten, HttpContext http, IHandler<FahrzeugVerbundBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugVerbundBefehl(Akteur(http), id, fahrzeug, daten.TraegerId), ct)).AlsAntwort()),
            "FahrzeugImEinsatzVerladen", "Fahrzeug von Hand verladen bzw. anhängen oder abladen; Teilnehmende und Einsatzleitung (FZ-08).");

        Doku<FahrzeugeDto>(g.MapGet("/fahrzeuge", async (HttpContext http, IHandler<FahrzeugeOhneEinsatzAbfrage, FahrzeugeDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugeOhneEinsatzAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "FahrzeugeOhneEinsatz", "Fahrzeuge ohne Einsatz gemäss Sichtbarkeit (FZ-07, BE-12).");

        Doku<FahrzeugsichtungErgebnisDto>(g.MapPost("/fahrzeuge/sichtungen", async (FahrzeugsichtungAnfrage daten, HttpContext http, IHandler<FahrzeugsichtungBefehl, FahrzeugsichtungErgebnisDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugsichtungBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "FahrzeugeMelden", "Gesehene Beacons melden (native App, FZ-04, FZ-05, FZ-09, FZ-15).");

        Doku<BeaconkonfigurationDto>(g.MapGet("/fahrzeuge/beacons", async (IHandler<BeaconkonfigurationAbfrage, BeaconkonfigurationDto> h, CancellationToken ct) =>
                (await h.Handle(new BeaconkonfigurationAbfrage(), ct)).AlsAntwort()),
            "BeaconsAbfragen", "Zu suchende UUIDs und Beacons der Fahrzeuge für die native App (FZ-06, FZ-12).");

        Doku<FahrzeugverwaltungDto>(v.MapGet("/fahrzeuge", async (IHandler<FahrzeugverwaltungAbfrage, FahrzeugverwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugverwaltungAbfrage(), ct)).AlsAntwort()),
            "FahrzeugverwaltungAbfragen", "Fahrzeugarten, Fahrzeuge und Einstellungen (FZ-02, FZ-03).");

        Doku<Erledigt>(v.MapPut("/fahrzeuge/einstellungen", async (FahrzeugeinstellungenDto daten, IHandler<FahrzeugeinstellungenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugeinstellungenAendernBefehl(daten), ct)).AlsAntwort()),
            "FahrzeugeinstellungenAendern", "Einstellungen der Fahrzeuge ändern (FZ-04 bis FZ-09).");

        Doku<FahrzeugartDto>(v.MapPost("/fahrzeugarten", async (FahrzeugartAnfrage daten, IHandler<FahrzeugartSpeichernBefehl, FahrzeugartDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugartSpeichernBefehl(null, daten), ct)).AlsAntwort()),
            "FahrzeugartAnlegen", "Fahrzeugart anlegen (FZ-02).");

        Doku<FahrzeugartDto>(v.MapPut("/fahrzeugarten/{id:guid}", async (Guid id, FahrzeugartAnfrage daten, IHandler<FahrzeugartSpeichernBefehl, FahrzeugartDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugartSpeichernBefehl(id, daten), ct)).AlsAntwort()),
            "FahrzeugartAendern", "Fahrzeugart ändern.");

        Doku<Erledigt>(v.MapDelete("/fahrzeugarten/{id:guid}", async (Guid id, HttpContext http, IHandler<FahrzeugartLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugartLoeschenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort()),
            "FahrzeugartLoeschen", "Unbenutzte Fahrzeugart löschen; mit «Endgültig löschen» samt Fahrzeugen (BE-13).");

        Doku<FahrzeugDto>(v.MapPost("/fahrzeuge", async (FahrzeugAnfrage daten, IHandler<FahrzeugSpeichernBefehl, FahrzeugDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugSpeichernBefehl(null, daten), ct)).AlsAntwort()),
            "FahrzeugAnlegen", "Fahrzeug anlegen (FZ-03).");

        Doku<FahrzeugDto>(v.MapPut("/fahrzeuge/{id:guid}", async (Guid id, FahrzeugAnfrage daten, IHandler<FahrzeugSpeichernBefehl, FahrzeugDto> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugSpeichernBefehl(id, daten), ct)).AlsAntwort()),
            "FahrzeugAendern", "Fahrzeug ändern.");

        Doku<Erledigt>(v.MapDelete("/fahrzeuge/{id:guid}", async (Guid id, IHandler<FahrzeugLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugLoeschenBefehl(id), ct)).AlsAntwort()),
            "FahrzeugLoeschen", "Fahrzeug löschen; bleibt für Replay und Einsatzlog erhalten.");

        Doku<Erledigt>(v.MapPut("/fahrzeuge/{id:guid}/beacon", async (Guid id, FahrzeugBeaconAnfrage daten, IHandler<FahrzeugBeaconBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugBeaconBefehl(id, daten), ct)).AlsAntwort()),
            "FahrzeugBeaconZuordnen", "Beacon einem Fahrzeug zuordnen («Beacon einlernen», FZ-12).");

        Doku<Erledigt>(v.MapPut("/fahrzeuge/{id:guid}/standort", async (Guid id, FahrzeugStandortAnfrage daten, IHandler<FahrzeugStandortBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugStandortBefehl(id, daten), ct)).AlsAntwort()),
            "FahrzeugStandortSetzen", "Standort von Hand setzen (FZ-03).");

        Doku<Erledigt>(v.MapPut("/fahrzeuge/{id:guid}/traeger", async (Guid id, FahrzeugTraegerAnfrage daten, HttpContext http, IHandler<FahrzeugVerbundBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugVerbundBefehl(Akteur(http), null, id, daten.TraegerId), ct)).AlsAntwort()),
            "FahrzeugVerladen", "Ausserhalb von Einsätzen verladen bzw. abladen (FZ-08).");

        var m = mandant.MapGroup("/verwaltung").WithTags("Mittel-Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.ChecklistenVerwalten));

        Doku<IReadOnlyList<FahrzeugartwahlDto>>(m.MapGet("/fahrzeugarten/auswahl", async (IHandler<FahrzeugartenAuswahlAbfrage, IReadOnlyList<FahrzeugartwahlDto>> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugartenAuswahlAbfrage(), ct)).AlsAntwort()),
            "FahrzeugartenAuswahl", "Fahrzeugarten zur Auswahl in den Fahrzeuglisten der Checklisten (CL-03).");

        Doku<MaengellisteDto>(m.MapGet("/maengel", async (IHandler<MaengellisteAbfrage, MaengellisteDto> h, CancellationToken ct) =>
                (await h.Handle(new MaengellisteAbfrage(), ct)).AlsAntwort()),
            "MaengelAbfragen", "Mängelliste: offene und in den letzten 90 Tagen behobene Mängel (CL-08).");

        Doku<MangelDto>(m.MapPost("/maengel", async (FahrzeugmangelAnfrage daten, HttpContext http, IHandler<MangelSpeichernBefehl, MangelDto> h, CancellationToken ct) =>
                (await h.Handle(new MangelSpeichernBefehl(Akteur(http), null, daten), ct)).AlsAntwort()),
            "MangelErfassen", "Mangel erfassen (CL-08).");

        Doku<MangelDto>(m.MapPut("/maengel/{id:guid}", async (Guid id, FahrzeugmangelAnfrage daten, HttpContext http, IHandler<MangelSpeichernBefehl, MangelDto> h, CancellationToken ct) =>
                (await h.Handle(new MangelSpeichernBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "MangelAendern", "Mangel ändern.");

        Doku<Erledigt>(m.MapDelete("/maengel/{id:guid}", async (Guid id, IHandler<MangelLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MangelLoeschenBefehl(id), ct)).AlsAntwort()),
            "MangelLoeschen", "Mangel löschen.");

        Doku<Erledigt>(m.MapPost("/maengel/{id:guid}/behoben", async (Guid id, MangelBehebenAnfrage daten, HttpContext http, IHandler<MangelBehebenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MangelBehebenBefehl(Akteur(http), id, daten.Bemerkung), ct)).AlsAntwort()),
            "MangelBeheben", "Mangel als behoben markieren (CL-08).");

        Doku<Erledigt>(m.MapPost("/maengel/{id:guid}/oeffnen", async (Guid id, IHandler<MangelOeffnenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MangelOeffnenBefehl(id), ct)).AlsAntwort()),
            "MangelOeffnen", "Behobenen Mangel wieder öffnen.");

        Doku<Erledigt>(m.MapPut("/maengel/fahrzeuge/{id:guid}/bereitschaft", async (Guid id, FahrzeugBereitschaftAnfrage daten, IHandler<FahrzeugBereitschaftBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FahrzeugBereitschaftBefehl(id, daten.Grund), ct)).AlsAntwort()),
            "FahrzeugBereitschaft", "Fahrzeug als nicht einsatzbereit kennzeichnen oder freigeben (CL-09).");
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

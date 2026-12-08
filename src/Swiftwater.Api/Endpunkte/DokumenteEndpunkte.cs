using Microsoft.AspNetCore.Http.Features;
using Microsoft.Net.Http.Headers;
using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Dokumente.Application;
using Swiftwater.Dokumente.Contracts;
using Swiftwater.Dokumente.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Dokumente: Ablage, Vorschläge, Freigaben für Externe und Fotos (Etappe 8).</summary>
internal static class DokumenteEndpunkte
{
    private const int DateiMax = Ablagewerte.DateiMbMax * 1024 * 1024;

    private static readonly Fehler ZuGross = Fehler.Validierung("dokumente.datei_groesse", "Die Datei ist leer oder zu gross.");

    private static readonly Fehler OhneZiel = Fehler.Validierung("dokumente.ziel", "Zielordner wählen.");

    public static IEndpointRouteBuilder MapDokumenteEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var g = mandant.MapGroup("/dokumente").WithTags("Dokumente")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        // ---------- Ablage ----------
        Doku<AblageDto>(g.MapGet(string.Empty, async (HttpContext http, IHandler<AblageAbfrage, AblageDto> h, CancellationToken ct) =>
                (await h.Handle(new AblageAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "AblageAbfragen", "Sichtbare Ordner und Einträge mit Favoriten, Lesebestätigungen und Abschnitten der Startseite (DO-01, DO-03, DO-06, DO-09).");

        Doku<IReadOnlyList<SuchtrefferDto>>(g.MapGet("/suche", async (string? begriff, HttpContext http, IHandler<SucheAbfrage, IReadOnlyList<SuchtrefferDto>> h, CancellationToken ct) =>
                (await h.Handle(new SucheAbfrage(Akteur(http), begriff), ct)).AlsAntwort()),
            "AblageSuchen", "Volltextsuche in Titel, Beschreibung, Schlagwörtern, Seiten und Dateitext mit Seite und Ausschnitt (DO-04).");

        Doku<EintragDetailDto>(g.MapGet("/eintraege/{id:guid}", async (Guid id, HttpContext http, IHandler<EintragAbfrage, EintragDetailDto> h, CancellationToken ct) =>
                (await h.Handle(new EintragAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "EintragAbfragen", "Eintrag mit Inhalt, Versionen und Pfad; vermerkt «zuletzt geöffnet» (DO-01, DO-02).");

        g.MapGet("/eintraege/{id:guid}/datei", async (Guid id, Guid? version, HttpContext http, IHandler<DateiAbfrage, Datei> h, CancellationToken ct) =>
                Ausliefern(http, await h.Handle(new DateiAbfrage(Akteur(http), id, version), ct)))
            .WithName("EintragDatei").WithSummary("Datei eines Eintrags, ohne Angabe die laufende Version (DO-02).")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .ProducesProblem(StatusCodes.Status404NotFound);

        Doku<EintragDto>(g.MapPost("/eintraege", async (EintragAnfrage daten, HttpContext http, IHandler<EintragAnlegenBefehl, EintragDto> h, CancellationToken ct) =>
                (await h.Handle(new EintragAnlegenBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "EintragAnlegen", "Seite oder Link anlegen; nur mit Redaktion im Ordner (DO-01, DO-05).");

        Doku<EintragDto>(g.MapPut("/eintraege/{id:guid}", async (Guid id, EintragAnfrage daten, HttpContext http, IHandler<EintragAendernBefehl, EintragDto> h, CancellationToken ct) =>
                (await h.Handle(new EintragAendernBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "EintragAendern", "Eintrag ändern; eine wesentliche Änderung verlangt eine neue Lesebestätigung (DO-05, DO-06).");

        Doku<Erledigt>(g.MapDelete("/eintraege/{id:guid}", async (Guid id, HttpContext http, IHandler<EintragLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new EintragLoeschenBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "EintragLoeschen", "Eintrag mit allen Versionen löschen (DO-05).");

        Doku<Erledigt>(g.MapPut("/eintraege/{id:guid}/ordner", async (Guid id, VerschiebenAnfrage daten, HttpContext http, IHandler<EintragVerschiebenBefehl, Erledigt> h, CancellationToken ct) =>
                daten.Ziel is not { } ziel
                    ? ResultAntworten.AlsProblem(OhneZiel)
                    : (await h.Handle(new EintragVerschiebenBefehl(Akteur(http), id, ziel), ct)).AlsAntwort()),
            "EintragVerschieben", "Eintrag in einen anderen Ordner verschieben; Redaktion in beiden Ordnern (DO-05).");

        Doku<EintragDto>(g.MapPost("/ordner/{ordnerId:guid}/dateien", async (Guid ordnerId, string? name, HttpContext http, IHandler<DateiHochladenBefehl, EintragDto> h, CancellationToken ct) =>
                await LesenAsync(http, DateiMax, ct) is not { } daten
                    ? ResultAntworten.AlsProblem(ZuGross)
                    : (await h.Handle(new DateiHochladenBefehl(Akteur(http), ordnerId, name, daten), ct)).AlsAntwort())
                .Accepts<byte[]>("application/octet-stream", "*/*"),
            "DateiHochladen", "Datei als Rohdaten hochladen, Dateiname als Parameter; Typ und Inhalt werden geprüft (DO-01, DO-07).");

        Doku<EintragDto>(g.MapPost("/eintraege/{id:guid}/versionen", async (Guid id, string? name, bool? wesentlich, HttpContext http, IHandler<VersionHochladenBefehl, EintragDto> h, CancellationToken ct) =>
                await LesenAsync(http, DateiMax, ct) is not { } daten
                    ? ResultAntworten.AlsProblem(ZuGross)
                    : (await h.Handle(new VersionHochladenBefehl(Akteur(http), id, name, daten, wesentlich ?? true), ct)).AlsAntwort())
                .Accepts<byte[]>("application/octet-stream", "*/*"),
            "VersionHochladen", "Neue Version einer Datei hochladen; ältere über der eingestellten Zahl werden gelöscht (DO-02).");

        Doku<EintragDto>(g.MapPost("/eintraege/{id:guid}/versionen/{versionId:guid}/wiederherstellen", async (Guid id, Guid versionId, HttpContext http, IHandler<VersionWiederherstellenBefehl, EintragDto> h, CancellationToken ct) =>
                (await h.Handle(new VersionWiederherstellenBefehl(Akteur(http), id, versionId), ct)).AlsAntwort()),
            "VersionWiederherstellen", "Frühere Version als neue laufende Version übernehmen (DO-02).");

        Doku<EintragDto>(g.MapPost("/eintraege/{id:guid}/bestaetigen", async (Guid id, HttpContext http, IHandler<BestaetigenBefehl, EintragDto> h, CancellationToken ct) =>
                (await h.Handle(new BestaetigenBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "EintragBestaetigen", "Gelesen bestätigen (DO-06).");

        Doku<BestaetigungenDto>(g.MapGet("/eintraege/{id:guid}/bestaetigungen", async (Guid id, HttpContext http, IHandler<BestaetigungenAbfrage, BestaetigungenDto> h, CancellationToken ct) =>
                (await h.Handle(new BestaetigungenAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "BestaetigungenAbfragen", "Stand der Lesebestätigungen je Person; nur Redaktion (DO-06).");

        Doku<BestaetigungenDto>(g.MapPost("/eintraege/{id:guid}/erinnern", async (Guid id, HttpContext http, IHandler<ErinnernBefehl, BestaetigungenDto> h, CancellationToken ct) =>
                (await h.Handle(new ErinnernBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "BestaetigungErinnern", "Offene Personen per Push erinnern; nur Redaktion (DO-06).");

        Doku<Erledigt>(g.MapPut("/eintraege/{id:guid}/favorit", async (Guid id, HttpContext http, IHandler<FavoritBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FavoritBefehl(Akteur(http), id, true), ct)).AlsAntwort()),
            "FavoritSetzen", "Eintrag als Favorit merken (DO-09).");

        Doku<Erledigt>(g.MapDelete("/eintraege/{id:guid}/favorit", async (Guid id, HttpContext http, IHandler<FavoritBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FavoritBefehl(Akteur(http), id, false), ct)).AlsAntwort()),
            "FavoritEntfernen", "Favorit entfernen (DO-09).");

        // ---------- Vorschläge ----------
        Doku<IReadOnlyList<VorschlagDto>>(g.MapGet("/vorschlaege", async (HttpContext http, IHandler<MeineVorschlaegeAbfrage, IReadOnlyList<VorschlagDto>> h, CancellationToken ct) =>
                (await h.Handle(new MeineVorschlaegeAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "MeineVorschlaege", "Eigene Vorschläge mit Stand und Antwort (DO-10).");

        Doku<VorschlagDto>(g.MapPost("/vorschlaege", async (VorschlagAnfrage daten, HttpContext http, IHandler<VorschlagBefehl, VorschlagDto> h, CancellationToken ct) =>
                (await h.Handle(new VorschlagBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "VorschlagSenden", "Neuen Eintrag, neue Version oder Hinweis vorschlagen (DO-10).");

        Doku<VorschlagDto>(g.MapPost("/vorschlaege/{id:guid}/datei", async (Guid id, string? name, HttpContext http, IHandler<VorschlagDateiBefehl, VorschlagDto> h, CancellationToken ct) =>
                await LesenAsync(http, DateiMax, ct) is not { } daten
                    ? ResultAntworten.AlsProblem(ZuGross)
                    : (await h.Handle(new VorschlagDateiBefehl(Akteur(http), id, name, daten), ct)).AlsAntwort())
                .Accepts<byte[]>("application/octet-stream", "*/*"),
            "VorschlagDatei", "Datei zum eigenen offenen Vorschlag hochladen (DO-10).");

        g.MapGet("/vorschlaege/{id:guid}/datei", async (Guid id, HttpContext http, IHandler<VorschlagDateiAbfrage, Datei> h, CancellationToken ct) =>
                Ausliefern(http, await h.Handle(new VorschlagDateiAbfrage(Akteur(http), id), ct)))
            .WithName("VorschlagDateiLaden").WithSummary("Datei eines Vorschlags; eigene oder mit Redaktion im Ordner.")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .ProducesProblem(StatusCodes.Status404NotFound);

        Doku<IReadOnlyList<VorschlagDto>>(g.MapGet("/eingang", async (HttpContext http, IHandler<EingangAbfrage, IReadOnlyList<VorschlagDto>> h, CancellationToken ct) =>
                (await h.Handle(new EingangAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "VorschlaegeEingang", "Vorschläge zu Ordnern mit Redaktion (DO-10).");

        Doku<VorschlagDto>(g.MapPut("/eingang/{id:guid}", async (Guid id, VorschlagBearbeitenAnfrage daten, HttpContext http, IHandler<VorschlagBearbeitenBefehl, VorschlagDto> h, CancellationToken ct) =>
                (await h.Handle(new VorschlagBearbeitenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "VorschlagBearbeiten", "Vorschlag übernehmen, ablehnen oder erledigen; die Person wird benachrichtigt (DO-10).");

        // ---------- Verwaltung der Ablage ----------
        var v = mandant.MapGroup("/verwaltung/dokumente").WithTags("Dokumente")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.DokumenteVerwalten));

        Doku<AblageVerwaltungDto>(v.MapGet(string.Empty, async (IHandler<AblageVerwaltungAbfrage, AblageVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new AblageVerwaltungAbfrage(), ct)).AlsAntwort()),
            "AblageVerwaltungAbfragen", "Einstellungen der Ablage, Katalog der Dateitypen und belegter Speicher (DO-07, DO-08).");

        Doku<Erledigt>(v.MapPut("/einstellungen", async (AblageeinstellungenDto daten, IHandler<AblageeinstellungenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new AblageeinstellungenBefehl(daten), ct)).AlsAntwort()),
            "AblageeinstellungenAendern", "Dateitypen, Grössen, Versionen, Offline, Externe und Startseite einstellen (DO-07, DO-08, DO-12).");

        Doku<IReadOnlyList<OrdnerDto>>(v.MapGet("/ordner", async (HttpContext http, IHandler<OrdnerVerwaltungAbfrage, IReadOnlyList<OrdnerDto>> h, CancellationToken ct) =>
                (await h.Handle(new OrdnerVerwaltungAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "OrdnerVerwaltungAbfragen", "Alle Ordner mit Rechten und Zahl der Personen mit Lesezugriff (DO-03).");

        Doku<OrdnerDto>(v.MapPost("/ordner", async (OrdnerAnfrage daten, HttpContext http, IHandler<OrdnerAnlegenBefehl, OrdnerDto> h, CancellationToken ct) =>
                (await h.Handle(new OrdnerAnlegenBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "OrdnerAnlegen", "Ordner anlegen (DO-03).");

        Doku<Erledigt>(v.MapPut("/ordner/{id:guid}", async (Guid id, OrdnerAnfrage daten, HttpContext http, IHandler<OrdnerAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new OrdnerAendernBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "OrdnerAendern", "Name und Rechte eines Ordners ändern (DO-03).");

        Doku<Erledigt>(v.MapPut("/ordner/{id:guid}/position", async (Guid id, VerschiebenAnfrage daten, HttpContext http, IHandler<OrdnerVerschiebenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new OrdnerVerschiebenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "OrdnerVerschieben", "Ordner verschieben oder neu einordnen (DO-03).");

        Doku<Erledigt>(v.MapDelete("/ordner/{id:guid}", async (Guid id, HttpContext http, IHandler<OrdnerLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new OrdnerLoeschenBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "OrdnerLoeschen", "Leeren Ordner löschen (DO-03).");

        // ---------- Externe im Einsatz ----------
        var e = mandant.MapGroup("/einsaetze/{einsatzId:guid}").WithTags("Dokumente")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<IReadOnlyList<ExternDto>>(e.MapGet("/dokumente/extern", async (Guid einsatzId, HttpContext http, IHandler<FreigabenAbfrage, IReadOnlyList<ExternDto>> h, CancellationToken ct) =>
                (await h.Handle(new FreigabenAbfrage(Akteur(http), einsatzId), ct)).AlsAntwort()),
            "DokumentFreigabenAbfragen", "Freigaben für Externe im Einsatz (DO-11).");

        Doku<ExternNeuDto>(e.MapPost("/dokumente/extern", async (Guid einsatzId, ExternAnfrage daten, HttpContext http, IHandler<FreigebenBefehl, ExternNeuDto> h, CancellationToken ct) =>
                (await h.Handle(new FreigebenBefehl(Akteur(http), einsatzId, daten), ct)).AlsAntwort()),
            "DokumentFreigeben", "Eintrag für Externe freigeben; der Link wird nur jetzt angezeigt und endet mit dem Einsatz (DO-11).");

        Doku<Erledigt>(e.MapDelete("/dokumente/extern/{id:guid}", async (Guid einsatzId, Guid id, HttpContext http, IHandler<FreigabeZuruecknehmenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FreigabeZuruecknehmenBefehl(Akteur(http), einsatzId, id), ct)).AlsAntwort()),
            "DokumentFreigabeZuruecknehmen", "Freigabe zurücknehmen (DO-11).");

        // ---------- Fotos ----------
        Doku<FotosDto>(e.MapGet("/fotos", async (Guid einsatzId, HttpContext http, IHandler<FotosAbfrage, FotosDto> h, CancellationToken ct) =>
                (await h.Handle(new FotosAbfrage(Akteur(http), einsatzId), ct)).AlsAntwort()),
            "FotosAbfragen", "Fotos des Einsatzes mit Standort, Richtung und Bemerkung (FO-01, FO-04).");

        Doku<FotoDto>(e.MapPost("/fotos", async (Guid einsatzId, FotoAnfrage daten, HttpContext http, IHandler<FotoSendenBefehl, FotoDto> h, CancellationToken ct) =>
                (await h.Handle(new FotoSendenBefehl(Akteur(http), einsatzId, daten), ct)).AlsAntwort()),
            "FotoSenden", "Foto mit Vorschau, Aufnahmezeit und Standort senden; Metadaten werden entfernt (FO-01 bis FO-03).");

        e.MapGet("/fotos/{id:guid}/bild", async (Guid einsatzId, Guid id, bool? vorschau, HttpContext http, IHandler<FotoBildAbfrage, Datei> h, CancellationToken ct) =>
                Ausliefern(http, await h.Handle(new FotoBildAbfrage(Akteur(http), einsatzId, id, vorschau == true), ct)))
            .WithName("FotoBild").WithSummary("Bild oder Vorschau eines Fotos (FO-04).")
            .Produces(StatusCodes.Status200OK, contentType: "image/jpeg")
            .ProducesProblem(StatusCodes.Status404NotFound);

        Doku<FotoDto>(e.MapPut("/fotos/{id:guid}", async (Guid einsatzId, Guid id, FotoBemerkungAnfrage daten, HttpContext http, IHandler<FotoAendernBefehl, FotoDto> h, CancellationToken ct) =>
                (await h.Handle(new FotoAendernBefehl(Akteur(http), einsatzId, id, daten.Bemerkung), ct)).AlsAntwort()),
            "FotoAendern", "Bemerkung ändern; eigene Fotos oder Einsatzleitung (FO-05).");

        Doku<Erledigt>(e.MapDelete("/fotos/{id:guid}", async (Guid einsatzId, Guid id, HttpContext http, IHandler<FotoLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FotoLoeschenBefehl(Akteur(http), einsatzId, id), ct)).AlsAntwort()),
            "FotoLoeschen", "Foto löschen; eigene Fotos oder Einsatzleitung (FO-05).");

        var f = mandant.MapGroup("/verwaltung/fotos").WithTags("Dokumente")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.FunktionenEinstellen));

        Doku<FotoeinstellungenDto>(f.MapGet(string.Empty, async (IHandler<FotoeinstellungenAbfrage, FotoeinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new FotoeinstellungenAbfrage(), ct)).AlsAntwort()),
            "FotoeinstellungenAbfragen", "Speicher je Einsatz, Bildgrösse und Qualität (FO-08).");

        Doku<Erledigt>(f.MapPut(string.Empty, async (FotoeinstellungenDto daten, IHandler<FotoeinstellungenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FotoeinstellungenBefehl(daten), ct)).AlsAntwort()),
            "FotoeinstellungenAendern", "Einstellungen der Fotos ändern (FO-08).");

        // ---------- Externe (ohne Anmeldung, mit Token) ----------
        var gast = mandant.MapGroup("/gast/dokumente/{token}").WithTags("Dokumente").AllowAnonymous();
        Doku<GastDokumentDto>(gast.MapGet(string.Empty, async (string token, IHandler<GastDokumentAbfrage, GastDokumentDto> h, CancellationToken ct) =>
                (await h.Handle(new GastDokumentAbfrage(token), ct)).AlsAntwort()),
            "GastDokumentAbfragen", "Freigegebener Eintrag für Externe, solange der Einsatz läuft (DO-11).");

        gast.MapGet("/datei", async (string token, HttpContext http, IHandler<GastDateiAbfrage, Datei> h, CancellationToken ct) =>
                Ausliefern(http, await h.Handle(new GastDateiAbfrage(token), ct)))
            .WithName("GastDokumentDatei").WithSummary("Datei des freigegebenen Eintrags für Externe (DO-11).")
            .Produces(StatusCodes.Status200OK, contentType: "application/octet-stream")
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    /// <summary>
    /// Liefert eine Datei aus. Hochgeladene Inhalte laufen in einer Sandbox und werden nie als Skript ausgeführt;
    /// nur sichere Typen (PDF, Bilder ohne SVG) zeigt der Browser direkt an, alles andere wird heruntergeladen.
    /// </summary>
    private static IResult Ausliefern(HttpContext http, Result<Datei> r)
    {
        if (!r.IstErfolg)
        {
            return ResultAntworten.AlsProblem(r.Fehler);
        }

        var d = r.Wert;
        var kopf = http.Response.Headers;
        kopf.XContentTypeOptions = "nosniff";
        kopf.ContentSecurityPolicy = "sandbox; default-src 'none'; img-src 'self' data:; style-src 'unsafe-inline'; frame-ancestors 'none'";
        kopf.CacheControl = "private, no-store";
        if (d.Anzeigen)
        {
            var cd = new ContentDispositionHeaderValue("inline");
            cd.SetHttpFileName(d.Dateiname);
            kopf.ContentDisposition = cd.ToString();
            return TypedResults.File(d.Daten, d.Inhaltstyp);
        }

        return TypedResults.File(d.Daten, d.Inhaltstyp, d.Dateiname);
    }

    /// <summary>Liest den Body bis zur Grenze; null bei leerem oder zu grossem Inhalt.</summary>
    private static async Task<byte[]?> LesenAsync(HttpContext http, int max, CancellationToken ct)
    {
        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } grenze)
        {
            grenze.MaxRequestBodySize = max + 1L;
        }

        if (http.Request.ContentLength is > 0 and var l && l > max)
        {
            return null;
        }

        using var ms = new MemoryStream();
        var puffer = new byte[81920];
        int n;
        while ((n = await http.Request.Body.ReadAsync(puffer, ct)) > 0)
        {
            if (ms.Length + n > max)
            {
                return null;
            }

            ms.Write(puffer, 0, n);
        }

        return ms.Length == 0 ? null : ms.ToArray();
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

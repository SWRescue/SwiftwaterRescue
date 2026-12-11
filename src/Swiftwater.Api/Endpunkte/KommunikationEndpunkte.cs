using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Kommunikation.Application;
using Swiftwater.Kommunikation.Contracts;
using Swiftwater.Kommunikation.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Kommunikation: Funk, E-Mail-Alarm, Erreichbarkeit und Probealarm (Etappe 7).</summary>
internal static class KommunikationEndpunkte
{
    private const string SchluesselHeader = "X-Swiftwater-Schluessel";

    // «*/*» zuletzt: Accepts filtert sonst schon beim Routing, und ein unbekanntes Format endete als 404 statt als
    // verständlicher Fehler «funk.format» aus der Domäne.
    private static readonly string[] Audioformate = ["audio/webm", "audio/ogg", "audio/mp4", "audio/aac", "audio/mpeg", "audio/wav", "*/*"];

    private static readonly Fehler ZuGross = Fehler.Validierung("funk.audio", "Die Aufnahme ist leer oder zu gross.");

    public static IEndpointRouteBuilder MapKommunikationEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var g = mandant.MapGroup(string.Empty).WithTags("Kommunikation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        // ---------- Funk im Einsatz ----------
        Doku<FunkDto>(g.MapGet("/einsaetze/{id:guid}/funk", async (Guid id, HttpContext http, IHandler<FunkAbfrage, FunkDto> h, CancellationToken ct) =>
                (await h.Handle(new FunkAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "FunkAbfragen", "Funk im Einsatz: Kanäle mit den Rechten der Person, Stummschaltungen und Gastlinks (FK-01 bis FK-18).");

        Doku<IReadOnlyList<DurchsageDto>>(g.MapGet("/einsaetze/{id:guid}/funk/durchsagen", async (Guid id, HttpContext http, IHandler<DurchsagenAbfrage, IReadOnlyList<DurchsageDto>> h, CancellationToken ct) =>
                (await h.Handle(new DurchsagenAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "DurchsagenAbfragen", "Durchsagen der hörbaren Kanäle mit Transkript, auch nach dem Einsatzende (FK-07, FK-09).");

        Doku<DurchsageDto>(g.MapPost("/einsaetze/{id:guid}/funk/durchsagen", async (Guid id, Guid kanal, int dauerMs, DateTimeOffset? aufgenommen, HttpContext http, IHandler<DurchsageSendenBefehl, DurchsageDto> h, CancellationToken ct) =>
                await LesenAsync(http, Durchsage.MaxBytes, ct) is not { } audio
                    ? ResultAntworten.AlsProblem(ZuGross)
                    : (await h.Handle(new DurchsageSendenBefehl(Akteur(http), id, kanal, audio, http.Request.ContentType, dauerMs, aufgenommen), ct)).AlsAntwort())
                .Accepts<byte[]>(Audioformate[0], Audioformate[1..]),
            "DurchsageSenden", "Durchsage senden: Aufnahme als Rohdaten mit Audio-Content-Type, Kanal, Dauer und Aufnahmezeitpunkt (FK-01, FK-05, FK-06).");

        g.MapGet("/einsaetze/{id:guid}/funk/durchsagen/{durchsageId:guid}/audio", async (Guid id, Guid durchsageId, HttpContext http, IHandler<AufnahmeAbfrage, Audiodatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new AufnahmeAbfrage(Akteur(http), id, durchsageId), ct)))
            .WithName("DurchsageAudio").WithSummary("Aufnahme einer Durchsage abspielen.")
            .Produces(StatusCodes.Status200OK, contentType: "audio/webm")
            .ProducesProblem(StatusCodes.Status404NotFound);

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/funk/kanaele", async (Guid id, EinsatzKanaeleAnfrage daten, HttpContext http, IHandler<EinsatzKanaeleBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzKanaeleBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "FunkKanaeleSetzen", "Kanäle des Einsatzes anpassen (FK-02); nur Einsatzleitung.");

        Doku<KonferenzDto>(g.MapPost("/einsaetze/{id:guid}/funk/konferenz/{kanalId:guid}", async (Guid id, Guid kanalId, HttpContext http, IHandler<KonferenzBefehl, KonferenzDto> h, CancellationToken ct) =>
                (await h.Handle(new KonferenzBefehl(Akteur(http), id, kanalId), ct)).AlsAntwort()),
            "KonferenzToken", "Zugang zur Live-Konferenz eines Kanals (FK-12, FK-13).");

        Doku<KonferenzDto>(g.MapPost("/einsaetze/{id:guid}/funk/konferenz/gemeinsam", async (Guid id, HttpContext http, IHandler<GemeinsameKonferenzBefehl, KonferenzDto> h, CancellationToken ct) =>
                (await h.Handle(new GemeinsameKonferenzBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "GemeinsameKonferenzToken", "Zugang zur gemeinsamen Konferenz aller Organisationen eines gemeinsamen Einsatzes (PO-09).");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/funk/konferenz/beitritt", async (Guid id, KonferenzBeitrittAnfrage daten, HttpContext http, IHandler<KonferenzBeitrittBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KonferenzBeitrittBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "KonferenzBeitritt", "Beitritt oder Austritt der Konferenz im Einsatzlog vermerken (FK-15).");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/funk/stumm", async (Guid id, StummAnfrage daten, HttpContext http, IHandler<StummBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new StummBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "FunkStumm", "Person oder Externe in einem Kanal stumm- oder lautschalten (FK-14); nur Einsatzleitung.");

        Doku<GastlinkNeuDto>(g.MapPost("/einsaetze/{id:guid}/funk/gaeste", async (Guid id, GastlinkAnfrage daten, HttpContext http, IHandler<GastlinkAnlegenBefehl, GastlinkNeuDto> h, CancellationToken ct) =>
                (await h.Handle(new GastlinkAnlegenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "GastlinkAnlegen", "Link für Externe in einen Kanal anlegen (FK-10); der Token wird nur jetzt angezeigt.");

        Doku<Erledigt>(g.MapDelete("/einsaetze/{id:guid}/funk/gaeste/{linkId:guid}", async (Guid id, Guid linkId, HttpContext http, IHandler<GastlinkEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new GastlinkEntfernenBefehl(Akteur(http), id, linkId), ct)).AlsAntwort()),
            "GastlinkEntfernen", "Link für Externe entfernen (FK-10).");

        // ---------- Gäste (ohne Anmeldung, mit Token) ----------
        var gast = mandant.MapGroup("/gast/funk/{token}").WithTags("Kommunikation").AllowAnonymous();
        Doku<GastFunkDto>(gast.MapGet(string.Empty, async (string token, IHandler<GastFunkAbfrage, GastFunkDto> h, CancellationToken ct) =>
                (await h.Handle(new GastFunkAbfrage(token), ct)).AlsAntwort()),
            "GastFunkAbfragen", "Funk für Externe: Kanal, Rechte und Einsatzkräfte ohne Namen (FK-10).");

        Doku<KonferenzDto>(gast.MapPost("/konferenz", async (string token, IHandler<GastKonferenzBefehl, KonferenzDto> h, CancellationToken ct) =>
                (await h.Handle(new GastKonferenzBefehl(token), ct)).AlsAntwort()),
            "GastKonferenzToken", "Zugang zur Live-Konferenz für Externe.");

        Doku<IReadOnlyList<DurchsageDto>>(gast.MapGet("/durchsagen", async (string token, IHandler<GastDurchsagenAbfrage, IReadOnlyList<DurchsageDto>> h, CancellationToken ct) =>
                (await h.Handle(new GastDurchsagenAbfrage(token), ct)).AlsAntwort()),
            "GastDurchsagenAbfragen", "Durchsagen des Kanals seit dem Anlegen des Links.");

        Doku<DurchsageDto>(gast.MapPost("/durchsagen", async (string token, int dauerMs, DateTimeOffset? aufgenommen, HttpContext http, IHandler<GastDurchsageBefehl, DurchsageDto> h, CancellationToken ct) =>
                await LesenAsync(http, Durchsage.MaxBytes, ct) is not { } audio
                    ? ResultAntworten.AlsProblem(ZuGross)
                    : (await h.Handle(new GastDurchsageBefehl(token, audio, http.Request.ContentType, dauerMs, aufgenommen), ct)).AlsAntwort())
                .Accepts<byte[]>(Audioformate[0], Audioformate[1..]),
            "GastDurchsageSenden", "Durchsage als Externe senden, wenn der Link Sprechen erlaubt.");

        gast.MapGet("/durchsagen/{durchsageId:guid}/audio", async (string token, Guid durchsageId, IHandler<GastAufnahmeAbfrage, Audiodatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new GastAufnahmeAbfrage(token, durchsageId), ct)))
            .WithName("GastDurchsageAudio").WithSummary("Aufnahme einer Durchsage für Externe.")
            .Produces(StatusCodes.Status200OK, contentType: "audio/webm")
            .ProducesProblem(StatusCodes.Status404NotFound);

        // ---------- Fälligkeiten, Webhook, Cron ----------
        Doku<Erledigt>(g.MapPost("/faelligkeiten", async (IHandler<FaelligkeitenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FaelligkeitenBefehl(false, null), ct)).AlsAntwort()),
            "FaelligkeitenAusfuehren", "Fällige Arbeiten ausführen (IMAP-Abruf, stiller Test, Probealarm); offene Apps rufen das etwa jede Minute auf.");

        var offen = mandant.MapGroup(string.Empty).WithTags("Kommunikation").AllowAnonymous();
        Doku<Erledigt>(offen.MapPost("/faelligkeiten/cron", async (HttpContext http, IHandler<FaelligkeitenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FaelligkeitenBefehl(true, Schluessel(http)), ct)).AlsAntwort()),
            "FaelligkeitenCron", "Fällige Arbeiten für den Cron-Job des Hostings; Schlüssel im Header X-Swiftwater-Schluessel oder als ?schluessel= (EM-07).");

        Doku<MailabrufDto>(offen.MapPost("/mailalarm/webhook", async (HttpContext http, IHandler<MailWebhookBefehl, MailabrufDto> h, CancellationToken ct) =>
                await LesenAsync(http, Mailverarbeitung.MaxBytes, ct) is not { } roh
                    ? ResultAntworten.AlsProblem(Fehler.Validierung("mail.unlesbar", "Die E-Mail lässt sich nicht lesen."))
                    : (await h.Handle(new MailWebhookBefehl(Schluessel(http), roh), ct)).AlsAntwort())
                .Accepts<byte[]>("message/rfc822", "*/*"),
            "MailWebhook", "Rohe E-Mail (RFC 5322) im Body; Schlüssel im Header X-Swiftwater-Schluessel oder als ?schluessel= (EM-07).");

        // ---------- Geräte der Person ----------
        Doku<Erledigt>(g.MapPost("/geraete/zustand", async (GeraetezustandAnfrage daten, HttpContext http, IHandler<GeraetMeldenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new GeraetMeldenBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "GeraetezustandMelden", "Zustand der nativen App melden (ER-01).");

        Doku<Erledigt>(g.MapPost("/geraete/quittung", async (QuittungAnfrage daten, HttpContext http, IHandler<GeraetQuittierenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new GeraetQuittierenBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "StillerTestQuittieren", "Empfang eines stillen Tests quittieren (ER-03).");

        Doku<Erledigt>(g.MapDelete("/geraete/zustand/{geraet}", async (string geraet, HttpContext http, IHandler<GeraetEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new GeraetEntfernenBefehl(Akteur(http), geraet), ct)).AlsAntwort()),
            "GeraetezustandEntfernen", "Gerät abmelden, z. B. beim Abmelden in der App.");

        Doku<MeineErreichbarkeitDto>(g.MapGet("/meine/erreichbarkeit", async (HttpContext http, IHandler<MeineErreichbarkeitAbfrage, MeineErreichbarkeitDto> h, CancellationToken ct) =>
                (await h.Handle(new MeineErreichbarkeitAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "MeineErreichbarkeit", "Eigene Erreichbarkeit und nächster Probealarm (ER-07).");

        // ---------- Verwaltung: Konnektivität ----------
        var k = mandant.MapGroup("/verwaltung").WithTags("Kommunikation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.KonnektivitaetEinstellen));

        Doku<FunkVerwaltungDto>(k.MapGet("/funk", async (IHandler<FunkVerwaltungAbfrage, FunkVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new FunkVerwaltungAbfrage(), ct)).AlsAntwort()),
            "FunkVerwaltungAbfragen", "Funkeinstellungen, Kanäle und Funk je Einsatztyp (FK-11).");

        Doku<Erledigt>(k.MapPut("/funk/einstellungen", async (FunkeinstellungenAnfrage daten, IHandler<FunkeinstellungenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FunkeinstellungenBefehl(daten), ct)).AlsAntwort()),
            "FunkeinstellungenAendern", "Funkeinstellungen, Medienserver und Transkription ändern (FK-11, FK-17).");

        Doku<KanalDto>(k.MapPost("/funk/kanaele", async (KanalAnfrage daten, IHandler<KanalAnlegenBefehl, KanalDto> h, CancellationToken ct) =>
                (await h.Handle(new KanalAnlegenBefehl(daten), ct)).AlsAntwort()),
            "KanalAnlegen", "Funkkanal anlegen (FK-02).");

        Doku<Erledigt>(k.MapPut("/funk/kanaele/{kanalId:guid}", async (Guid kanalId, KanalAnfrage daten, IHandler<KanalAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KanalAendernBefehl(kanalId, daten), ct)).AlsAntwort()),
            "KanalAendern", "Funkkanal ändern oder deaktivieren (FK-02).");

        Doku<Erledigt>(k.MapPut("/funk/kanaele/reihenfolge", async (EinsatzKanaeleAnfrage daten, IHandler<KanalReihenfolgeBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KanalReihenfolgeBefehl(daten.Kanaele), ct)).AlsAntwort()),
            "KanalReihenfolge", "Reihenfolge der Funkkanäle setzen.");

        Doku<Erledigt>(k.MapPut("/funk/typen/{typId:guid}", async (Guid typId, FunkTypDto daten, IHandler<FunkTypBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FunkTypBefehl(typId, daten), ct)).AlsAntwort()),
            "FunkTypAendern", "Funk je Einsatztyp: Konferenz, Durchsagen, Transkription, Externe, Kanäle, Aufbewahrung, Stufe (FK-11).");

        Doku<VerbindungstestDto>(k.MapPost("/funk/test/medien", async (IHandler<MedientestBefehl, VerbindungstestDto> h, CancellationToken ct) =>
                (await h.Handle(new MedientestBefehl(), ct)).AlsAntwort()),
            "MedienserverTesten", "Verbindung zum Medienserver prüfen.");

        Doku<VerbindungstestDto>(k.MapPost("/funk/test/transkription", async (IHandler<TranskriptionstestBefehl, VerbindungstestDto> h, CancellationToken ct) =>
                (await h.Handle(new TranskriptionstestBefehl(), ct)).AlsAntwort()),
            "TranskriptionTesten", "Transkriptionsdienst mit einer kurzen Stille prüfen.");

        Doku<MailalarmDto>(k.MapGet("/mailalarm", async (IHandler<MailalarmAbfrage, MailalarmDto> h, CancellationToken ct) =>
                (await h.Handle(new MailalarmAbfrage(), ct)).AlsAntwort()),
            "MailalarmAbfragen", "Postfach, Regeln je Einsatztyp und Verlauf der letzten 30 E-Mails (EM-08).");

        Doku<Erledigt>(k.MapPut("/mailalarm/postfach", async (MailpostfachAnfrage daten, IHandler<MailpostfachBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MailpostfachBefehl(daten), ct)).AlsAntwort()),
            "MailpostfachAendern", "IMAP-Postfach ändern (EM-07); ein leeres Passwort behält das bisherige.");

        Doku<Erledigt>(k.MapPut("/mailalarm/regeln/{typId:guid}", async (Guid typId, MailregelDto daten, IHandler<MailregelBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MailregelBefehl(typId, daten), ct)).AlsAntwort()),
            "MailregelAendern", "Regel des E-Mail-Alarms je Einsatztyp (EM-01 bis EM-05).");

        Doku<MailschluesselDto>(k.MapPost("/mailalarm/schluessel", async (IHandler<MailschluesselBefehl, MailschluesselDto> h, CancellationToken ct) =>
                (await h.Handle(new MailschluesselBefehl(), ct)).AlsAntwort()),
            "MailschluesselErneuern", "Neuen Schlüssel für Webhook und Cron-Job erzeugen; wird nur jetzt angezeigt (EM-07).");

        Doku<VerbindungstestDto>(k.MapPost("/mailalarm/test", async (IHandler<MailtestBefehl, VerbindungstestDto> h, CancellationToken ct) =>
                (await h.Handle(new MailtestBefehl(), ct)).AlsAntwort()),
            "MailpostfachTesten", "Verbindung zum Postfach prüfen (EM-08).");

        Doku<MailabrufDto>(k.MapPost("/mailalarm/abrufen", async (IHandler<MailabrufBefehl, MailabrufDto> h, CancellationToken ct) =>
                (await h.Handle(new MailabrufBefehl(), ct)).AlsAntwort()),
            "MailpostfachAbrufen", "Postfach jetzt abrufen (EM-08).");

        Doku<MailpruefungDto>(k.MapPost("/mailalarm/pruefen", async (MailpruefungAnfrage daten, IHandler<MailpruefenBefehl, MailpruefungDto> h, CancellationToken ct) =>
                (await h.Handle(new MailpruefenBefehl(daten), ct)).AlsAntwort()),
            "MailPruefen", "Beispiel-E-Mail gegen die Regeln prüfen, ohne zu starten (EM-08).");

        // ---------- Verwaltung: Erreichbarkeit ----------
        var e = mandant.MapGroup("/verwaltung/erreichbarkeit").WithTags("Kommunikation")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.ErreichbarkeitPruefen));

        Doku<ErreichbarkeitDto>(e.MapGet(string.Empty, async (IHandler<ErreichbarkeitAbfrage, ErreichbarkeitDto> h, CancellationToken ct) =>
                (await h.Handle(new ErreichbarkeitAbfrage(), ct)).AlsAntwort()),
            "ErreichbarkeitAbfragen", "Ampel je Person und Gerät mit Gründen (ER-02, ER-04).");

        Doku<Erledigt>(e.MapPut("/einstellungen", async (ErreichbarkeitseinstellungenDto daten, IHandler<ErreichbarkeitseinstellungenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ErreichbarkeitseinstellungenBefehl(daten), ct)).AlsAntwort()),
            "ErreichbarkeitseinstellungenAendern", "Stiller Test, Mindestversion und Probealarm einstellen (ER-03, ER-05).");

        Doku<VersandDto>(e.MapPost("/test", async (IHandler<StillerTestBefehl, VersandDto> h, CancellationToken ct) =>
                (await h.Handle(new StillerTestBefehl(), ct)).AlsAntwort()),
            "StillerTestSenden", "Stillen Test jetzt an alle gemeldeten Geräte senden (ER-03).");

        Doku<VersandDto>(e.MapPost("/probealarm", async (IHandler<ProbealarmBefehl, VersandDto> h, CancellationToken ct) =>
                (await h.Handle(new ProbealarmBefehl(), ct)).AlsAntwort()),
            "ProbealarmAusloesen", "Probealarm jetzt auslösen; nicht während eines scharfen Einsatzes (ER-05, ER-06).");

        return app;
    }

    /// <summary>Liest den Body bis zur Grenze; null bei leerem oder zu grossem Inhalt.</summary>
    private static async Task<byte[]?> LesenAsync(HttpContext http, int max, CancellationToken ct)
    {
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

    private static IResult Datei(Result<Audiodatei> r) =>
        r.IstErfolg ? TypedResults.File(r.Wert.Daten, r.Wert.Format) : ResultAntworten.AlsProblem(r.Fehler);

    private static string? Schluessel(HttpContext http) =>
        http.Request.Headers.TryGetValue(SchluesselHeader, out var h) && !string.IsNullOrEmpty(h) ? h.ToString() : http.Request.Query["schluessel"].ToString();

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

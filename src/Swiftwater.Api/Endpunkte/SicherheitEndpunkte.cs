using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Sicherheit.Application;
using Swiftwater.Sicherheit.Contracts;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Contracts;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Sicherheit (Notruf, Wasserzeit, Totmann) und Umwelt (Pegel und Abfluss, Unwetterwarnungen) (Etappe 6, 11g).</summary>
internal static class SicherheitEndpunkte
{
    public static IEndpointRouteBuilder MapSicherheitEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var g = mandant.MapGroup(string.Empty).WithTags("Sicherheit")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        // ---------- Sicherheit im Einsatz ----------
        Doku<SicherheitsstandDto>(g.MapGet("/einsaetze/{id:guid}/sicherheit", async (Guid id, HttpContext http, IHandler<SicherheitsstandAbfrage, SicherheitsstandDto> h, CancellationToken ct) =>
                (await h.Handle(new SicherheitsstandAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "SicherheitsstandAbfragen", "Laufende Notrufe, Wasserzeiten, Kälteschutz, Wassertemperatur, offene Totmann-Meldungen und Hinweise; prüft dabei Warnungen und Totmann.");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/notrufe", async (Guid id, NotrufAnfrage daten, HttpContext http, IHandler<NotrufAusloesenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new NotrufAusloesenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "NotrufAusloesen", "Notruf mit eigenem Standort auslösen (SO-01 bis SO-03); nur Teilnehmende.");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/notrufe/{notrufId:guid}/quittieren", async (Guid id, Guid notrufId, HttpContext http, IHandler<NotrufQuittierenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new NotrufQuittierenBefehl(Akteur(http), id, notrufId), ct)).AlsAntwort()),
            "NotrufQuittieren", "Notruf quittieren: «Ich komme» (SO-04).");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/notrufe/{notrufId:guid}/beenden", async (Guid id, Guid notrufId, HttpContext http, IHandler<NotrufBeendenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new NotrufBeendenBefehl(Akteur(http), id, notrufId), ct)).AlsAntwort()),
            "NotrufBeenden", "Notruf beenden; die auslösende Person oder die Einsatzleitung (SO-05).");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/wasserzeit/start", async (Guid id, WasserzeitAnfrage daten, HttpContext http, IHandler<WasserzeitStartenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new WasserzeitStartenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "WasserzeitStarten", "Wasserzeit starten, für sich selbst oder als Einsatzleitung für andere (WZT-01).");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/wasserzeit/ende", async (Guid id, WasserzeitAnfrage daten, HttpContext http, IHandler<WasserzeitBeendenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new WasserzeitBeendenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "WasserzeitBeenden", "Wasserzeit beenden (WZT-01).");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/kaelteschutz", async (Guid id, KaelteschutzAnfrage daten, HttpContext http, IHandler<KaelteschutzSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KaelteschutzSetzenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "KaelteschutzSetzen", "Kälteschutz im Einsatz setzen, für sich oder als Einsatzleitung für andere (WZT-03).");

        Doku<Erledigt>(g.MapPut("/einsaetze/{id:guid}/wassertemperatur", async (Guid id, WassertemperaturAnfrage daten, HttpContext http, IHandler<WassertemperaturSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new WassertemperaturSetzenBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "WassertemperaturSetzen", "Wassertemperatur von Hand setzen oder entfernen (WZT-04); nur Einsatzleitung.");

        Doku<Erledigt>(g.MapPost("/einsaetze/{id:guid}/totmann/{meldungId:guid}", async (Guid id, Guid meldungId, TotmannAntwortAnfrage daten, HttpContext http, IHandler<TotmannAntwortBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new TotmannAntwortBefehl(Akteur(http), id, meldungId, daten), ct)).AlsAntwort()),
            "TotmannAntworten", "Totmann-Meldung beantworten: «ok» von der Person, «kontakt» von der Einsatzleitung (TM-03, TM-05).");

        // ---------- Pegel und Abfluss ----------
        Doku<MessstationenDto>(g.MapGet("/umwelt/messstationen", async (HttpContext http, IHandler<MessstationenAbfrage, MessstationenDto> h, CancellationToken ct) =>
                (await h.Handle(new MessstationenAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "MessstationenAbfragen", "Alle Messstationen des BAFU mit aktuellen Werten und die persönlichen Stationen (PA-01, PA-02, PA-07).");

        Doku<EinsatzMessstationenDto>(g.MapGet("/einsaetze/{id:guid}/messstationen", async (Guid id, HttpContext http, IHandler<EinsatzMessstationenAbfrage, EinsatzMessstationenDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzMessstationenAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "EinsatzMessstationenAbfragen", "Nächste Messstationen zu den PLS und die zu Beginn und am Ende festgehaltenen Werte (PA-04, PA-06).");

        Doku<Erledigt>(g.MapPut("/umwelt/meine-messstationen", async (MeineStationenAnfrage daten, HttpContext http, IHandler<MeineStationenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new MeineStationenBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "MeineMessstationenSetzen", "Persönliche Messstationen (höchstens 20) (PA-07).");

        // ---------- Fliessgeschwindigkeit ----------
        Doku<FliessvorhersageDto>(g.MapGet("/einsaetze/{id:guid}/fliessvorhersage", async (Guid id, HttpContext http, IHandler<EinsatzFliessAbfrage, FliessvorhersageDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzFliessAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "FliessvorhersageAbfragen", "Vorhersage der Fliessgeschwindigkeit an der Bezugsstation des PLS mit Driftspanne; meldet relevante Veränderungen ins Log und an die Einsatzleitung (PA-09, PA-10).");

        Doku<IReadOnlyList<StationsgeschwindigkeitDto>>(g.MapGet("/umwelt/fliessgeschwindigkeiten", async (IHandler<StationsgeschwindigkeitenAbfrage, IReadOnlyList<StationsgeschwindigkeitDto>> h, CancellationToken ct) =>
                (await h.Handle(new StationsgeschwindigkeitenAbfrage(), ct)).AlsAntwort()),
            "FliessgeschwindigkeitenAbfragen", "Aktuelle Fliessgeschwindigkeit und Driftspanne der Stationen mit Kennlinie (PA-12).");

        Doku<KennlinieDto>(g.MapGet("/umwelt/kennlinien/{station}", async (string station, IHandler<KennlinieAbfrage, KennlinieDto> h, CancellationToken ct) =>
                (await h.Handle(new KennlinieAbfrage(station), ct)).AlsAntwort()),
            "KennlinieAbfragen", "Kennlinie einer Station mit Querprofilen und Kennwerten; stösst die Berechnung an, wenn sie fehlt (PA-09).");

        // ---------- Unwetterwarnungen ----------
        Doku<UnwetterDto>(g.MapGet("/umwelt/unwetter", async (Guid? einsatz, HttpContext http, IHandler<UnwetterAbfrage, UnwetterDto> h, CancellationToken ct) =>
                (await h.Handle(new UnwetterAbfrage(Akteur(http), einsatz), ct)).AlsAntwort()),
            "UnwetterAbfragen", "Unwetterwarnungen von MeteoSchweiz mit Warngebieten für die Karte; mit Einsatz gemäss Funktion «meteo», ohne gemäss «Auch ohne Einsatz» (UW-01, UW-06).");

        Doku<EinsatzUnwetterDto>(g.MapGet("/einsaetze/{id:guid}/unwetter", async (Guid id, HttpContext http, IHandler<EinsatzUnwetterAbfrage, EinsatzUnwetterDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzUnwetterAbfrage(Akteur(http), id), ct)).AlsAntwort()),
            "EinsatzUnwetterAbfragen", "Warnungen, die PLS oder Einsatzkräfte betreffen; meldet dabei neue oder höhere Warnungen ins Log und an die Teilnehmenden (UW-04, UW-05).");

        // ---------- Persönliche Vorgabe ----------
        Doku<PersoenlicherKaelteschutzDto>(g.MapGet("/ich/kaelteschutz", async (HttpContext http, IHandler<PersoenlicherKaelteschutzAbfrage, PersoenlicherKaelteschutzDto> h, CancellationToken ct) =>
                (await h.Handle(new PersoenlicherKaelteschutzAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "MeinKaelteschutzAbfragen", "Persönliche Vorgabe des Kälteschutzes und zuletzt verwendeter (WZT-03).");

        Doku<Erledigt>(g.MapPut("/ich/kaelteschutz", async (MeinKaelteschutzAnfrage daten, HttpContext http, IHandler<PersoenlicherKaelteschutzBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PersoenlicherKaelteschutzBefehl(Akteur(http), daten.Kaelteschutz), ct)).AlsAntwort()),
            "MeinKaelteschutzSetzen", "Persönliche Vorgabe des Kälteschutzes setzen oder entfernen (WZT-03).");

        // ---------- Verwaltung ----------
        var funktionen = Policies.Recht(Rechte.FunktionenEinstellen);
        var v = mandant.MapGroup("/verwaltung").WithTags("Sicherheit-Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(funktionen);

        Doku<SicherheitseinstellungenDto>(v.MapGet("/sicherheit", async (IHandler<SicherheitseinstellungenAbfrage, SicherheitseinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new SicherheitseinstellungenAbfrage(), ct)).AlsAntwort()),
            "SicherheitseinstellungenAbfragen", "Einstellungen von Notruf, Wasserzeit und Totmann (SO-06, WZT-02, TM-01).");

        Doku<Erledigt>(v.MapPut("/sicherheit", async (SicherheitseinstellungenDto daten, IHandler<SicherheitseinstellungenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new SicherheitseinstellungenAendernBefehl(daten), ct)).AlsAntwort()),
            "SicherheitseinstellungenAendern", "Einstellungen von Notruf, Wasserzeit und Totmann ändern.");

        Doku<UmwelteinstellungenDto>(v.MapGet("/umwelt", async (IHandler<UmwelteinstellungenAbfrage, UmwelteinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new UmwelteinstellungenAbfrage(), ct)).AlsAntwort()),
            "UmwelteinstellungenAbfragen", "Einstellungen «Pegel und Abfluss»: Umkreis, Stationen je PLS, Seen (PA-05).");

        Doku<Erledigt>(v.MapPut("/umwelt", async (UmwelteinstellungenDto daten, IHandler<UmwelteinstellungenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new UmwelteinstellungenAendernBefehl(daten), ct)).AlsAntwort()),
            "UmwelteinstellungenAendern", "Einstellungen «Pegel und Abfluss» ändern.");

        Doku<IReadOnlyList<QuellenstandDto>>(v.MapGet("/umwelt/quellen", async (IHandler<QuellenstandAbfrage, IReadOnlyList<QuellenstandDto>> h, CancellationToken ct) =>
                (await h.Handle(new QuellenstandAbfrage(), ct)).AlsAntwort()),
            "UmweltquellenAbfragen", "Stand der Datenquellen der Messstationen (PA-08).");

        Doku<IReadOnlyList<KennlinieKurzDto>>(v.MapGet("/umwelt/kennlinien", async (IHandler<KennlinienAbfrage, IReadOnlyList<KennlinieKurzDto>> h, CancellationToken ct) =>
                (await h.Handle(new KennlinienAbfrage(), ct)).AlsAntwort()),
            "KennlinienAbfragen", "Berechnete Kennlinien des Mandanten (PA-09).");

        Doku<KennlinieDto>(v.MapPost("/umwelt/kennlinien/{station}/berechnen", async (string station, IHandler<KennlinieBerechnenBefehl, KennlinieDto> h, CancellationToken ct) =>
                (await h.Handle(new KennlinieBerechnenBefehl(station), ct)).AlsAntwort()),
            "KennlinieBerechnen", "Kennlinie einer Station sofort neu berechnen (BAFU-Datenplattform, bis rund eine Minute).");

        Doku<KennlinieDto>(v.MapPut("/umwelt/kennlinien/{station}", async (string station, KennlinieAnfrage daten, IHandler<KennlinieUebersteuernBefehl, KennlinieDto> h, CancellationToken ct) =>
                (await h.Handle(new KennlinieUebersteuernBefehl(station, daten), ct)).AlsAntwort()),
            "KennlinieUebersteuern", "Kennlinie von Hand setzen (a, m) oder die Übersteuerung aufheben (beide leer).");

        Doku<FliesseinstellungenDto>(v.MapGet("/umwelt/fliess", async (IHandler<FliesseinstellungenAbfrage, FliesseinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new FliesseinstellungenAbfrage(), ct)).AlsAntwort()),
            "FliesseinstellungenAbfragen", "Einstellungen der Fliessgeschwindigkeit: Driftfaktoren und Schwellen der Meldungen (PA-09, PA-10).");

        Doku<Erledigt>(v.MapPut("/umwelt/fliess", async (FliesseinstellungenDto daten, IHandler<FliesseinstellungenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new FliesseinstellungenAendernBefehl(daten), ct)).AlsAntwort()),
            "FliesseinstellungenAendern", "Einstellungen der Fliessgeschwindigkeit ändern.");

        var karte = mandant.MapGroup("/verwaltung").WithTags("Sicherheit-Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.KarteEinstellen));

        Doku<UnwettereinstellungenDto>(karte.MapGet("/unwetter", async (IHandler<UnwettereinstellungenAbfrage, UnwettereinstellungenDto> h, CancellationToken ct) =>
                (await h.Handle(new UnwettereinstellungenAbfrage(), ct)).AlsAntwort()),
            "UnwettereinstellungenAbfragen", "Einstellungen «Unwetterwarnungen»: Gefahrentypen, Mindeststufe, ohne Einsatz, Meldungen, Umkreis (UW-07).");

        Doku<Erledigt>(karte.MapPut("/unwetter", async (UnwettereinstellungenDto daten, IHandler<UnwettereinstellungenAendernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new UnwettereinstellungenAendernBefehl(daten), ct)).AlsAntwort()),
            "UnwettereinstellungenAendern", "Einstellungen «Unwetterwarnungen» ändern.");

        Doku<UnwetterstandDto>(karte.MapGet("/unwetter/stand", async (bool? frisch, IHandler<UnwetterstandAbfrage, UnwetterstandDto> h, CancellationToken ct) =>
                (await h.Handle(new UnwetterstandAbfrage(frisch == true), ct)).AlsAntwort()),
            "UnwetterstandAbfragen", "Stand der Quelle der Unwetterwarnungen; mit «frisch» sofort abrufen (Testen, «Jetzt abrufen») (UW-03, UW-07).");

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

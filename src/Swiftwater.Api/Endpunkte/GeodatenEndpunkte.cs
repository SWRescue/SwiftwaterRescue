using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Gewässernetz und Objekte am Gewässer für alle Angemeldeten; Quellen nur für die Plattform-Administration (Etappe 5).</summary>
internal static class GeodatenEndpunkte
{
    public static IEndpointRouteBuilder MapGeodatenEndpunkte(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/geodaten").WithTags("Geodaten")
            .RequireAuthorization()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        g.MapGet("/gewaessernetz", async (double? radius, double? breite, double? laenge, double? sued, double? west, double? nord, double? ost,
                HttpContext http, IHandler<GewaessernetzAbfrage, GewaessernetzDto> h, CancellationToken ct) =>
                (await h.Handle(new GewaessernetzAbfrage(Akteur(http), new AusschnittAnfrage(radius, breite, laenge, sued, west, nord, ost)), ct)).AlsAntwort())
            .WithName("GewaessernetzAbfragen")
            .WithSummary("Gewässernetz eines Umkreises (Radius, Breite, Länge) oder Rechtecks (Süd, West, Nord, Ost) für Suchgebiet und Flussdistanz (SG-10).")
            .Produces<GewaessernetzDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPut("/gewaessernetz", async (GewaessernetzMeldenAnfrage daten, HttpContext http, IHandler<GewaessernetzMeldenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new GewaessernetzMeldenBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("GewaessernetzMelden")
            .WithSummary("Gewässernetz aus der direkten Abfrage des Geräts für alle; nur nach einer Antwort «Ausstehend» an dieselbe Person (Rückfall).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/gewaessernetz/ergebnisse", async (GeraeteergebnisseAnfrage daten, IHandler<GeraeteergebnisseBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new GeraeteergebnisseBefehl(daten.Ergebnisse), ct)).AlsAntwort())
            .WithName("GeraeteergebnisseMelden")
            .WithSummary("Ergebnisse der direkten Abfragen des Geräts bei Overpass für die Statistik (KA-15).")
            .Produces(StatusCodes.Status204NoContent);

        g.MapGet("/objekte/{x:int}/{y:int}", async (int x, int y, IHandler<ObjektkachelAbfrage, ObjektkachelDto> h, CancellationToken ct) =>
                (await h.Handle(new ObjektkachelAbfrage(x, y), ct)).AlsAntwort())
            .WithName("ObjektkachelAbfragen")
            .WithSummary("Objekte am Gewässer einer Kachel von 0,1 Grad (x = Länge / 0,1, y = Breite / 0,1, abgerundet) (KA-16).")
            .Produces<ObjektkachelDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapGet("/objektarten", async (IHandler<ObjektartenAbfrage, IReadOnlyList<ObjektartDto>> h, CancellationToken ct) =>
                (await h.Handle(new ObjektartenAbfrage(), ct)).AlsAntwort())
            .WithName("ObjektartenAbfragen")
            .WithSummary("Arten von Objekten am Gewässer mit Kürzel und Symbol (KA-16).")
            .Produces<IReadOnlyList<ObjektartDto>>();

        var p = app.MapGroup("/api/plattform/geodaten").WithTags("Plattform-Administration")
            .RequireAuthorization(Policies.Plattformadministration)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        p.MapGet("/quellen", async (IHandler<QuellenAbfrage, GeodatenQuellenDto> h, CancellationToken ct) =>
                (await h.Handle(new QuellenAbfrage(), ct)).AlsAntwort())
            .WithName("GeodatenQuellenAbfragen")
            .WithSummary("Geodaten-Quellen: Reihenfolge, Ein/Aus, Overpass-Server, Haltedauer des Zwischenspeichers (KA-15).")
            .Produces<GeodatenQuellenDto>();

        p.MapPut("/quellen", async (GeodatenQuellenAnfrage daten, HttpContext http, IHandler<QuellenAendernBefehl, GeodatenQuellenDto> h, CancellationToken ct) =>
                (await h.Handle(new QuellenAendernBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("GeodatenQuellenAendern")
            .WithSummary("Geodaten-Quellen ändern; Verbindungen und Schlüssel stehen nur in der Konfiguration (ADR 0015).")
            .Produces<GeodatenQuellenDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        p.MapPost("/quellen/{quelle}/test", async (string quelle, QuellentestAnfrage daten, IHandler<QuellentestBefehl, QuellentestDto> h, CancellationToken ct) =>
                (await h.Handle(new QuellentestBefehl(quelle, daten), ct)).AlsAntwort())
            .WithName("GeodatenQuelleTesten")
            .WithSummary("PostGIS (postgis) oder PostGIS-API (pgapi) testen: Verbindung, Tabelle bzw. Layer und Beispielabfrage 5 km um den Punkt.")
            .Produces<QuellentestDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        p.MapGet("/statistik", async (IHandler<StatistikAbfrage, QuellenstatistikDto> h, CancellationToken ct) =>
                (await h.Handle(new StatistikAbfrage(), ct)).AlsAntwort())
            .WithName("GeodatenStatistikAbfragen")
            .WithSummary("Verwendung der Quellen je Server und Herkunft (Server oder Gerät).")
            .Produces<QuellenstatistikDto>();

        p.MapPost("/statistik/zuruecksetzen", async (HttpContext http, IHandler<StatistikZuruecksetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new StatistikZuruecksetzenBefehl(Akteur(http)), ct)).AlsAntwort())
            .WithName("GeodatenStatistikZuruecksetzen")
            .WithSummary("Statistik der Quellen zurücksetzen.")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }

    private static Guid Akteur(HttpContext http) => http.User.KontoId().Wert;
}

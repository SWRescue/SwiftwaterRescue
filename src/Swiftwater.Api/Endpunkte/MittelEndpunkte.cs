using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Mittel: Helikopter aus offenen ADS-B-Daten (Etappe 6).</summary>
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

using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Foederation.Application;
using Swiftwater.Foederation.Contracts;
using Swiftwater.Foederation.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Partnerorganisationen (Etappe 10d, PO-01 bis PO-03, PO-13): Verwaltung und Protokoll zwischen Instanzen.</summary>
internal static class FoederationEndpunkte
{
    /// <summary>Höchste Grösse einer Anfrage eines Partners.</summary>
    private const int AnfrageMax = 1024 * 1024;

    public static IEndpointRouteBuilder MapFoederationEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var v = mandant.MapGroup("/verwaltung/partner").WithTags("Partnerorganisationen")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.KonnektivitaetEinstellen));

        Doku<FoederationVerwaltungDto>(v.MapGet(string.Empty, async (IHandler<FoederationVerwaltungAbfrage, FoederationVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new FoederationVerwaltungAbfrage(), ct)).AlsAntwort()),
            "PartnerAbfragen", "Vereinbarungen mit Partnerorganisationen, eigene Adresse und Kennung (PO-01, PO-03).");

        Doku<PartnerGespeichertDto>(v.MapPost(string.Empty, async (PartnerSpeichernDto daten, HttpContext http, IHandler<PartnerSpeichernBefehl, PartnerGespeichertDto> h, CancellationToken ct) =>
                (await h.Handle(new PartnerSpeichernBefehl(Akteur(http), null, daten), ct)).AlsAntwort()),
            "PartnerAnlegen", "Vereinbarung anlegen; Schlüssel «neu» erzeugt einen, der nur in dieser Antwort steht.");

        Doku<PartnerGespeichertDto>(v.MapPut("/{id:guid}", async (Guid id, PartnerSpeichernDto daten, HttpContext http, IHandler<PartnerSpeichernBefehl, PartnerGespeichertDto> h, CancellationToken ct) =>
                (await h.Handle(new PartnerSpeichernBefehl(Akteur(http), id, daten), ct)).AlsAntwort()),
            "PartnerAendern", "Vereinbarung ändern; Schlüssel leer = behalten, «neu» = erzeugen, «-» = entfernen, sonst der erhaltene.");

        Doku<Erledigt>(v.MapDelete("/{id:guid}", async (Guid id, HttpContext http, IHandler<PartnerEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PartnerEntfernenBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "PartnerEntfernen", "Vereinbarung entfernen.");

        Doku<PartnertestDto>(v.MapPost("/{id:guid}/test", async (Guid id, HttpContext http, IHandler<PartnerTestBefehl, PartnertestDto> h, CancellationToken ct) =>
                (await h.Handle(new PartnerTestBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "PartnerTesten", "Verbindung in beide Richtungen prüfen und den Stand des Partners holen (PO-01).");

        Doku<FoederationVerwaltungDto>(v.MapPost("/test", async (HttpContext http, IHandler<StillerTestBefehl, FoederationVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new StillerTestBefehl(Akteur(http)), ct)).AlsAntwort()),
            "PartnerAlleTesten", "Stiller Test sofort: alle aktiven Partner prüfen und die Ampel nachführen (ER-10).");

        Doku<FoederationVerwaltungDto>(v.MapPut("/test", async (PartnertestEinstellungDto daten, HttpContext http, IHandler<PartnertestEinstellenBefehl, FoederationVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new PartnertestEinstellenBefehl(Akteur(http), daten.TaeglichTesten), ct)).AlsAntwort()),
            "PartnertestEinstellen", "Stillen Test einmal am Tag ein- oder ausschalten (ER-10).");

        // Protokoll zwischen Instanzen (ADR 0006): signiert, ohne Anmeldung; nicht Teil des Vertrags der Web-App
        app.MapGroup($"/fed/v1/{{{MandantAufloesung.RoutenParameter}}}")
            .WithMetadata(new MandantEndpunkt())
            .AllowAnonymous()
            .ExcludeFromDescription()
            .MapPost("/{**route}", async (string route, HttpContext http, FoederationEmpfang empfang, CancellationToken ct) =>
            {
                if (http.Request.ContentLength > AnfrageMax)
                {
                    return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                }

                using var leser = new StreamReader(http.Request.Body);
                var puffer = new char[AnfrageMax + 1];
                var gelesen = await leser.ReadBlockAsync(puffer.AsMemory(), ct);
                if (gelesen > AnfrageMax)
                {
                    return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
                }

                var k = http.Request.Headers;
                var r = await empfang.ExternAsync(
                    k[Signatur.KopfKid].FirstOrDefault(),
                    k[Signatur.KopfZeit].FirstOrDefault(),
                    k[Signatur.KopfEinmalwert].FirstOrDefault(),
                    k[Signatur.KopfSignatur].FirstOrDefault(),
                    route,
                    new string(puffer, 0, gelesen),
                    ct);
                return r.IstErfolg
                    ? Results.Text(r.Wert?.ToJsonString() ?? "null", "application/json")
                    : ResultAntworten.AlsProblem(r.Fehler!);
            });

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

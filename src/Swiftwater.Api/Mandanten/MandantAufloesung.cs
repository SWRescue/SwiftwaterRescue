using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Mandanten;

/// <summary>Markiert Endpunkte unter <c>/api/t/{mandant}</c>.</summary>
internal sealed class MandantEndpunkt;

/// <summary>
/// Löst den Mandanten aus der Route <c>/api/t/{mandant}/…</c> auf und setzt ihn für die Anfrage (ADR 0004).
/// Als Middleware vor Anmeldung und Berechtigung, damit Policies (Mitgliedschaft, Rechte) den Mandanten kennen.
/// Unbekannte, ungültige und gesperrte Mandanten ergeben dasselbe 404, damit sich Kennungen nicht ausprobieren lassen.
/// </summary>
internal sealed class MandantAufloesung(RequestDelegate next)
{
    public const string RoutenParameter = "mandant";

    public static readonly Fehler NichtGefunden =
        Fehler.NichtGefunden("mandant.nicht_gefunden", "Diese Organisation gibt es nicht.");

    public async Task InvokeAsync(HttpContext http, IMandantKatalog katalog, IMandantKontextSetzen kontext)
    {
        if (http.GetEndpoint()?.Metadata.GetMetadata<MandantEndpunkt>() is null)
        {
            await next(http);
            return;
        }

        var kennung = http.GetRouteValue(RoutenParameter) as string;
        var mandant = kennung is null ? null : await katalog.NachKennungAsync(kennung, http.RequestAborted);
        if (mandant is not { Aktiv: true })
        {
            await ResultAntworten.AlsProblem(NichtGefunden).ExecuteAsync(http);
            return;
        }

        kontext.Setzen(mandant.Id, mandant.Verbindungsname);
        await next(http);
    }
}

internal static class MandantRouten
{
    /// <summary>Gruppe für alle Endpunkte mit Daten eines Mandanten.</summary>
    public static RouteGroupBuilder MapMandantGruppe(this IEndpointRouteBuilder app) =>
        app.MapGroup($"/api/t/{{{MandantAufloesung.RoutenParameter}}}")
            .WithMetadata(new MandantEndpunkt())
            .ProducesProblem(StatusCodes.Status404NotFound);
}

using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Mandanten;

/// <summary>
/// Löst den Mandanten aus der Route <c>/api/t/{mandant}/…</c> auf und setzt ihn für die Anfrage (ADR 0004).
/// Unbekannte, ungültige und gesperrte Mandanten ergeben dasselbe 404, damit sich Kennungen nicht ausprobieren lassen.
/// Ab Etappe 1 (Mitgliedschaft) prüft die Auflösung zusätzlich, ob das Konto dem Mandanten angehört.
/// </summary>
internal sealed class MandantAufloesung(IMandantKatalog katalog, IMandantKontextSetzen kontext) : IEndpointFilter
{
    public const string RoutenParameter = "mandant";

    public static readonly Fehler NichtGefunden =
        Fehler.NichtGefunden("mandant.nicht_gefunden", "Diese Organisation gibt es nicht.");

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var kennung = http.GetRouteValue(RoutenParameter) as string;
        var mandant = kennung is null ? null : await katalog.NachKennungAsync(kennung, http.RequestAborted);

        if (mandant is not { Aktiv: true })
        {
            return ResultAntworten.AlsProblem(NichtGefunden);
        }

        kontext.Setzen(mandant.Id, mandant.Verbindungsname);
        return await next(context);
    }
}

internal static class MandantRouten
{
    /// <summary>Gruppe für alle Endpunkte mit Daten eines Mandanten.</summary>
    public static RouteGroupBuilder MapMandantGruppe(this IEndpointRouteBuilder app) =>
        app.MapGroup($"/api/t/{{{MandantAufloesung.RoutenParameter}}}")
            .AddEndpointFilter<MandantAufloesung>()
            .ProducesProblem(StatusCodes.Status404NotFound);
}

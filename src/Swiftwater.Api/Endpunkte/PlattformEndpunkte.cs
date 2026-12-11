using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Plattform.Application.Mandanten.Abfragen;
using Swiftwater.Plattform.Application.Systeminfo.Abfragen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

internal static class PlattformEndpunkte
{
    public static IEndpointRouteBuilder MapPlattformEndpunkte(this IEndpointRouteBuilder app)
    {
        var gruppe = app.MapGroup("/api/plattform").WithTags("Plattform");

        gruppe.MapGet("/systeminfo", async (HttpContext http, IHandler<SysteminfoAbfrage, SysteminfoDto> handler, CancellationToken ct) =>
                (await handler.Handle(new SysteminfoAbfrage(http.User.Identity?.IsAuthenticated == true), ct)).AlsAntwort())
            .WithName("SysteminfoAbfragen")
            .WithSummary("Angaben zum laufenden System (Version, Kennung der Auslieferung, Sprachen); ohne Anmeldung, angemeldet mit Stand des Builds (VS-03, VS-04, VS-06).")
            .Produces<SysteminfoDto>()
            .AllowAnonymous();

        app.MapMandantGruppe()
            .MapGet("/info", async (string mandant, IHandler<MandantInfoAbfrage, MandantInfoDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MandantInfoAbfrage(mandant), ct)).AlsAntwort())
            .WithTags("Plattform")
            .WithName("MandantInfoAbfragen")
            .WithSummary("Öffentliche Angaben einer Organisation (Name), z. B. für die Anmeldeseite; ohne Anmeldung.")
            .Produces<MandantInfoDto>()
            .AllowAnonymous();

        return app;
    }
}

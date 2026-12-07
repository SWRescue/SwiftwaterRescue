using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Plattform.Application.Systeminfo.Abfragen;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

internal static class PlattformEndpunkte
{
    public static IEndpointRouteBuilder MapPlattformEndpunkte(this IEndpointRouteBuilder app)
    {
        var gruppe = app.MapGroup("/api/plattform").WithTags("Plattform");

        gruppe.MapGet("/systeminfo", async (IHandler<SysteminfoAbfrage, SysteminfoDto> handler, CancellationToken ct) =>
                (await handler.Handle(new SysteminfoAbfrage(), ct)).AlsAntwort())
            .WithName("SysteminfoAbfragen")
            .WithSummary("Angaben zum laufenden System (Version, Umgebung, Sprachen); ohne Anmeldung.")
            .Produces<SysteminfoDto>()
            .AllowAnonymous();

        return app;
    }
}

using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Application.Organisation;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Plattform.Application.Mandanten.Abfragen;
using Swiftwater.Plattform.Application.Mandanten.Anlegen;
using Swiftwater.Plattform.Application.Mandanten.Verwalten;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Organisationen anlegen, umbenennen, sperren und ihre Systemadministration einsetzen (Plattform-Administration).</summary>
internal static class PlattformVerwaltungEndpunkte
{
    public static IEndpointRouteBuilder MapPlattformVerwaltungEndpunkte(this IEndpointRouteBuilder app)
    {
        var gruppe = app.MapGroup("/api/plattform/mandanten").WithTags("Plattform-Administration")
            .RequireAuthorization(Policies.Plattformadministration)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        gruppe.MapGet("/", async (IHandler<MandantenAbfrage, IReadOnlyList<MandantDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new MandantenAbfrage(), ct)).AlsAntwort())
            .WithName("MandantenAbfragen")
            .WithSummary("Alle Organisationen, auch gesperrte.")
            .Produces<IReadOnlyList<MandantDto>>();

        gruppe.MapPost("/", async (MandantAnlegenAnfrage daten, IHandler<MandantAnlegenBefehl, MandantDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MandantAnlegenBefehl(daten.Kennung, daten.Name), ct)).AlsAntwort())
            .WithName("MandantAnlegen")
            .WithSummary("Neue Organisation; danach die erste Systemadministration einsetzen.")
            .Produces<MandantDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        gruppe.MapPut("/{kennung}", async (string kennung, MandantAendernAnfrage daten, IHandler<MandantAendernBefehl, MandantDto> handler, CancellationToken ct) =>
                (await handler.Handle(new MandantAendernBefehl(kennung, daten.Name, daten.Aktiv), ct)).AlsAntwort())
            .WithName("MandantAendern")
            .WithSummary("Name ändern, sperren oder entsperren.")
            .Produces<MandantDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        gruppe.MapPost("/{kennung}/systemadministratoren", async (
                string kennung,
                SystemadministratorAnfrage daten,
                IMandantKatalog katalog,
                IMandantKontextSetzen kontext,
                HttpContext http,
                CancellationToken ct) =>
            {
                // Auch für gesperrte Organisationen: Die Plattform-Administration richtet sie vor dem Freischalten ein.
                if (await katalog.NachKennungAsync(kennung, ct) is not { } mandant)
                {
                    return ResultAntworten.AlsProblem(MandantAufloesung.NichtGefunden);
                }

                // Handler erst nach dem Setzen holen: Der DbContext der Rollen braucht den Mandanten schon beim Erzeugen.
                kontext.Setzen(mandant.Id, mandant.Verbindungsname);
                var handler = http.RequestServices.GetRequiredService<IHandler<SystemadministratorEinsetzenBefehl, MitgliedDto>>();
                return (await handler.Handle(new SystemadministratorEinsetzenBefehl(daten), ct)).AlsAntwort();
            })
            .WithName("SystemadministratorEinsetzen")
            .WithSummary("Neues oder bestehendes Konto als Systemadministrator der Organisation einsetzen.")
            .Produces<MitgliedDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }
}

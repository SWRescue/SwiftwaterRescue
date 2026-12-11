using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Assistent.Application;
using Swiftwater.Assistent.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>AI-Assistent (Etappe 10c, AI-01 bis AI-08).</summary>
internal static class AssistentEndpunkte
{
    public static IEndpointRouteBuilder MapAssistentEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        var g = mandant.MapGroup("/assistent").WithTags("Assistent")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<AssistentModiDto>(g.MapGet("/modi", async (Guid? einsatz, HttpContext http, IHandler<AssistentModiAbfrage, AssistentModiDto> h, CancellationToken ct) =>
                (await h.Handle(new AssistentModiAbfrage(Akteur(http), einsatz), ct)).AlsAntwort()),
            "AssistentModiAbfragen", "Modus je Funktion in der Ansicht (Einsatz oder Verwaltung), höchster freigegebener Modus und eigene Wahl (AI-04).");

        Doku<Erledigt>(g.MapPut("/wahl", async (AssistentWahlDto daten, HttpContext http, IHandler<AssistentWahlBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new AssistentWahlBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "AssistentWahlSpeichern", "Eigene Wahl je Funktion im Profil; senkt den freigegebenen Modus (AI-04).");

        Doku<AssistentAntwortDto>(g.MapPost("/fragen", async (AssistentAnfrageDto daten, HttpContext http, IHandler<AssistentFragenBefehl, AssistentAntwortDto> h, CancellationToken ct) =>
                (await h.Handle(new AssistentFragenBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "AssistentFragen", "Auftrag an den Assistenten; die Antwort ist ein Vorschlag (AI-02, AI-03, AI-05, AI-08).")
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        var v = mandant.MapGroup("/verwaltung/assistent").WithTags("Assistent-Verwaltung")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.AssistentEinstellen));

        Doku<AssistentVerwaltungDto>(v.MapGet(string.Empty, async (IHandler<AssistentVerwaltungAbfrage, AssistentVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new AssistentVerwaltungAbfrage(), ct)).AlsAntwort()),
            "AssistentVerwaltungAbfragen", "Anbieter, Freigaben und Datenschutz des AI-Assistenten (AI-01, AI-04, AI-05).");

        Doku<Erledigt>(v.MapPut(string.Empty, async (AssistentSpeichernDto daten, HttpContext http, IHandler<AssistentSpeichernBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new AssistentSpeichernBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "AssistentVerwaltungSpeichern", "Einstellungen des AI-Assistenten speichern; Schlüssel leer = behalten, «-» = entfernen.");

        Doku<AssistenttestDto>(v.MapPost("/test", async (HttpContext http, IHandler<AssistentTestBefehl, AssistenttestDto> h, CancellationToken ct) =>
                (await h.Handle(new AssistentTestBefehl(Akteur(http)), ct)).AlsAntwort()),
            "AssistentTesten", "Verbindung zum Anbieter mit den gespeicherten Einstellungen prüfen.");

        Doku<AssistentverbrauchDto>(v.MapGet("/verbrauch", async (IHandler<AssistentVerbrauchAbfrage, AssistentverbrauchDto> h, CancellationToken ct) =>
                (await h.Handle(new AssistentVerbrauchAbfrage(), ct)).AlsAntwort()),
            "AssistentVerbrauchAbfragen", "Anfragen heute und in 30 Tagen je Funktion und Person (AI-06).");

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

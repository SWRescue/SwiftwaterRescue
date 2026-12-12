using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Checklisten.Application;
using Swiftwater.Checklisten.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Checklisten: Vorlagen in der Verwaltung, Ausfüllen im Einsatz und nach dem Einsatzende (Etappe 8).</summary>
internal static class ChecklistenEndpunkte
{
    public static IEndpointRouteBuilder MapChecklistenEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();

        // ---------- Verwaltung ----------
        var v = mandant.MapGroup("/verwaltung/checklisten").WithTags("Checklisten")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.ChecklistenVerwalten));

        Doku<IReadOnlyList<ChecklisteDto>>(v.MapGet(string.Empty, async (IHandler<ChecklistenAbfrage, IReadOnlyList<ChecklisteDto>> h, CancellationToken ct) =>
                (await h.Handle(new ChecklistenAbfrage(), ct)).AlsAntwort()),
            "ChecklistenAbfragen", "Vorlagen der Checklisten mit Anzahl ausgefüllter Listen (CL-01).");

        Doku<ChecklisteDto>(v.MapPost(string.Empty, async (ChecklisteAnfrage daten, IHandler<ChecklisteNeuBefehl, ChecklisteDto> h, CancellationToken ct) =>
                (await h.Handle(new ChecklisteNeuBefehl(daten), ct)).AlsAntwort()),
            "ChecklisteAnlegen", "Vorlage anlegen: Punkte, Einsatztypen, Spezialrollen und Zeitpunkt (CL-01 bis CL-03).");

        Doku<ChecklisteDto>(v.MapPut("/{id:guid}", async (Guid id, ChecklisteAnfrage daten, IHandler<ChecklisteAendernBefehl, ChecklisteDto> h, CancellationToken ct) =>
                (await h.Handle(new ChecklisteAendernBefehl(id, daten), ct)).AlsAntwort()),
            "ChecklisteAendern", "Vorlage ändern; ausgefüllte Listen behalten ihren Stand (CL-01).");

        Doku<Erledigt>(v.MapPut("/reihenfolge", async (ChecklistenReihenfolgeAnfrage daten, IHandler<ChecklistenEinordnenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ChecklistenEinordnenBefehl(daten.Ids), ct)).AlsAntwort()),
            "ChecklistenEinordnen", "Reihenfolge der Vorlagen (CL-01).");

        Doku<Erledigt>(v.MapDelete("/{id:guid}", async (Guid id, IHandler<ChecklisteLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ChecklisteLoeschenBefehl(id), ct)).AlsAntwort()),
            "ChecklisteLoeschen", "Vorlage löschen; mit ausgefüllten Listen nur deaktivieren (CL-01).");

        // ---------- Im Einsatz ----------
        var e = mandant.MapGroup("/einsaetze/{einsatzId:guid}/checklisten").WithTags("Checklisten")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<EinsatzChecklistenDto>(e.MapGet(string.Empty, async (Guid einsatzId, HttpContext http, IHandler<EinsatzChecklistenAbfrage, EinsatzChecklistenDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzChecklistenAbfrage(Akteur(http), einsatzId), ct)).AlsAntwort()),
            "EinsatzChecklistenAbfragen", "Eigene Checklisten im Einsatz bzw. nach dem Einsatzende (CL-04, CL-06).");

        Doku<ChecklistenlaufDto>(e.MapPut("/{checklisteId:guid}/punkte/{punktId}", async (Guid einsatzId, Guid checklisteId, string punktId, PunktwertAnfrage daten, Guid? fahrzeug, HttpContext http, IHandler<PunktSetzenBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new PunktSetzenBefehl(Akteur(http), einsatzId, checklisteId, punktId, daten.Wert, fahrzeug), ct)).AlsAntwort()),
            "ChecklistenpunktSetzen", "Wert eines Punkts sofort speichern (CL-04); mit «fahrzeug» in der Liste des Fahrzeugs (CL-02).");

        Doku<ChecklistenlaufDto>(e.MapPost("/{checklisteId:guid}/maengel", async (Guid einsatzId, Guid checklisteId, MangelAnfrage daten, Guid? fahrzeug, HttpContext http, IHandler<MangelMeldenBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new MangelMeldenBefehl(Akteur(http), einsatzId, checklisteId, daten, fahrzeug), ct)).AlsAntwort()),
            "MangelMelden", "Mangel zu einem Punkt melden (CL-05); bei Fahrzeuglisten auch in die Mängelliste des Fahrzeugs (CL-08).");

        Doku<ChecklistenlaufDto>(e.MapDelete("/maengel/{id:guid}", async (Guid einsatzId, Guid id, HttpContext http, IHandler<MangelZurueckziehenBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new MangelZurueckziehenBefehl(Akteur(http), einsatzId, id), ct)).AlsAntwort()),
            "MangelZurueckziehen", "Eigenen Mangel zurückziehen, solange die Liste offen ist (CL-05).");

        Doku<ChecklistenlaufDto>(e.MapPut("/{checklisteId:guid}/erledigt", async (Guid einsatzId, Guid checklisteId, ChecklisteErledigtAnfrage daten, Guid? fahrzeug, HttpContext http, IHandler<ChecklisteErledigtBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new ChecklisteErledigtBefehl(Akteur(http), einsatzId, checklisteId, daten.Erledigt, fahrzeug), ct)).AlsAntwort()),
            "ChecklisteErledigen", "Liste abschliessen oder wieder öffnen (CL-04).");

        // ---------- Ohne Einsatz ----------
        var m = mandant.MapGroup("/meine/checklisten").WithTags("Checklisten")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .RequireAuthorization(Policies.Mitglied);

        Doku<MeineChecklistenDto>(m.MapGet(string.Empty, async (HttpContext http, IHandler<MeineChecklistenAbfrage, MeineChecklistenDto> h, CancellationToken ct) =>
                (await h.Handle(new MeineChecklistenAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "MeineChecklistenAbfragen", "Offene Listen «nach Einsatzende» bis 30 Tage nach dem Ende (CL-06) und fällige Fahrzeugkontrollen (CL-07).");

        // ---------- Periodische Fahrzeugkontrollen (CL-07) ----------
        var k = mandant.MapGroup("/fahrzeugkontrollen").WithTags("Checklisten")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<ChecklistenlaufDto>(k.MapPut("/{fahrzeugId:guid}/{checklisteId:guid}/punkte/{punktId}", async (Guid fahrzeugId, Guid checklisteId, string punktId, PunktwertAnfrage daten, HttpContext http, IHandler<PunktSetzenBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new PunktSetzenBefehl(Akteur(http), Guid.Empty, checklisteId, punktId, daten.Wert, fahrzeugId), ct)).AlsAntwort()),
            "FahrzeugkontrollePunktSetzen", "Wert einer periodischen Kontrolle speichern; nach dem Erledigen beginnt eine neue (CL-07).");

        Doku<ChecklistenlaufDto>(k.MapPost("/{fahrzeugId:guid}/{checklisteId:guid}/maengel", async (Guid fahrzeugId, Guid checklisteId, MangelAnfrage daten, HttpContext http, IHandler<MangelMeldenBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new MangelMeldenBefehl(Akteur(http), Guid.Empty, checklisteId, daten, fahrzeugId), ct)).AlsAntwort()),
            "FahrzeugkontrolleMangelMelden", "Mangel aus einer periodischen Kontrolle melden, auch in die Mängelliste des Fahrzeugs (CL-07, CL-08).");

        Doku<ChecklistenlaufDto>(k.MapDelete("/maengel/{id:guid}", async (Guid id, HttpContext http, IHandler<MangelZurueckziehenBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new MangelZurueckziehenBefehl(Akteur(http), Guid.Empty, id), ct)).AlsAntwort()),
            "FahrzeugkontrolleMangelZurueckziehen", "Eigenen Mangel einer offenen Kontrolle zurückziehen (CL-07).");

        Doku<ChecklistenlaufDto>(k.MapPut("/{fahrzeugId:guid}/{checklisteId:guid}/erledigt", async (Guid fahrzeugId, Guid checklisteId, ChecklisteErledigtAnfrage daten, HttpContext http, IHandler<ChecklisteErledigtBefehl, ChecklistenlaufDto> h, CancellationToken ct) =>
                (await h.Handle(new ChecklisteErledigtBefehl(Akteur(http), Guid.Empty, checklisteId, daten.Erledigt, fahrzeugId), ct)).AlsAntwort()),
            "FahrzeugkontrolleErledigen", "Periodische Kontrolle erledigen bzw. wieder öffnen (CL-07).");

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

using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Planungen.Application;
using Swiftwater.Planungen.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Planungen (vorbereitete Übungen): Verwaltung, Übungsplan, Anmeldung und Start (Etappe 8).</summary>
internal static class PlanungenEndpunkte
{
    public static IEndpointRouteBuilder MapPlanungenEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();

        // ---------- Verwaltung ----------
        var v = mandant.MapGroup("/verwaltung/planungen").WithTags("Planungen")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.UebungenVorbereiten));

        Doku<IReadOnlyList<PlanungDto>>(v.MapGet(string.Empty, async (IHandler<PlanungenAbfrage, IReadOnlyList<PlanungDto>> h, CancellationToken ct) =>
                (await h.Handle(new PlanungenAbfrage(), ct)).AlsAntwort()),
            "PlanungenAbfragen", "Alle Planungen mit Stand und Anmeldungen (UE-01, UE-06, UE-08).");

        Doku<PlanungsauswahlDto>(v.MapGet("/auswahl", async (IHandler<PlanungsauswahlAbfrage, PlanungsauswahlDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungsauswahlAbfrage(), ct)).AlsAntwort()),
            "PlanungsauswahlAbfragen", "Einsatztypen mit «Planungen erlaubt», Einsatzgruppen und Personen für das Formular.");

        Doku<IReadOnlyList<PartnerAufgebotDto>>(v.MapGet("/partner", async (Guid typ, IHandler<PlanungPartnerOptionenAbfrage, IReadOnlyList<PartnerAufgebotDto>> h, CancellationToken ct) =>
                (await h.Handle(new PlanungPartnerOptionenAbfrage(typ), ct)).AlsAntwort()),
            "PlanungPartnerAbfragen", "Gemeinsame Übung: freigegebene Gruppen und aktive Personen der Partnerorganisationen für den Typ (PO-10).");

        Doku<PlanungDto>(v.MapPost(string.Empty, async (PlanungAnfrage daten, HttpContext http, IHandler<PlanungNeuBefehl, PlanungDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungNeuBefehl(Akteur(http), daten), ct)).AlsAntwort()),
            "PlanungAnlegen", "Planung anlegen (UE-01, UE-07 bis UE-09).");

        Doku<PlanungDto>(v.MapPut("/{id:guid}", async (Guid id, PlanungAnfrage daten, IHandler<PlanungAendernBefehl, PlanungDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungAendernBefehl(id, daten), ct)).AlsAntwort()),
            "PlanungAendern", "Planung ändern; gestartete sind gesperrt (UE-06).");

        Doku<PlanungDto>(v.MapPost("/{id:guid}/kopie", async (Guid id, HttpContext http, IHandler<PlanungKopierenBefehl, PlanungDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungKopierenBefehl(id, Akteur(http)), ct)).AlsAntwort()),
            "PlanungKopieren", "Planung kopieren, im Übungsplan ausgeblendet (UE-06).");

        Doku<PlanungDto>(v.MapPost("/{id:guid}/zuruecksetzen", async (Guid id, IHandler<PlanungZuruecksetzenBefehl, PlanungDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungZuruecksetzenBefehl(id), ct)).AlsAntwort()),
            "PlanungZuruecksetzen", "Nach dem Ende des Einsatzes wieder vorbereiten; Anmeldungen werden gelöscht (UE-06).");

        Doku<Erledigt>(v.MapDelete("/{id:guid}", async (Guid id, IHandler<PlanungLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PlanungLoeschenBefehl(id), ct)).AlsAntwort()),
            "PlanungLoeschen", "Planung löschen; nicht während der Einsatz läuft.");

        Doku<OeffentlichDto>(v.MapGet("/{id:guid}/oeffentlich", async (Guid id, IHandler<PlanungOeffentlichAbfrage, OeffentlichDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungOeffentlichAbfrage(id), ct)).AlsAntwort()),
            "PlanungOeffentlichAbfragen", "Link der öffentlichen Ansicht einer Planung (OE-05).");

        Doku<OeffentlichDto>(v.MapPut("/{id:guid}/oeffentlich", async (Guid id, OeffentlichAnfrage daten, IHandler<PlanungOeffentlichBefehl, OeffentlichDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungOeffentlichBefehl(id, daten), ct)).AlsAntwort()),
            "PlanungOeffentlichSetzen", "Öffentliche Ansicht einer Planung ein- oder ausschalten; bis zum Start zeigt der Link eine Warteseite (OE-05).");

        Doku<IReadOnlyList<UebungselementDto>>(v.MapGet("/{id:guid}/elemente", async (Guid id, IHandler<UebungselementeAbfrage, IReadOnlyList<UebungselementDto>> h, CancellationToken ct) =>
                (await h.Handle(new UebungselementeAbfrage(id), ct)).AlsAntwort()),
            "UebungselementeAbfragen", "Übungselemente einer Planung (UE-02).");

        Doku<UebungselementDto>(v.MapPost("/{id:guid}/elemente", async (Guid id, UebungselementAnfrage daten, IHandler<UebungselementNeuBefehl, UebungselementDto> h, CancellationToken ct) =>
                (await h.Handle(new UebungselementNeuBefehl(id, daten), ct)).AlsAntwort()),
            "UebungselementAnlegen", "Übungselement anlegen: PLS, Rettling, Sichtung, externe Einsatzkraft oder deren Entfernen (UE-02, UE-03).");

        Doku<UebungselementDto>(v.MapPut("/{id:guid}/elemente/{elementId:guid}", async (Guid id, Guid elementId, UebungselementAnfrage daten, IHandler<UebungselementAendernBefehl, UebungselementDto> h, CancellationToken ct) =>
                (await h.Handle(new UebungselementAendernBefehl(id, elementId, daten), ct)).AlsAntwort()),
            "UebungselementAendern", "Übungselement ändern; freigegebene sind gesperrt, die Art bleibt bei Bezügen.");

        Doku<Erledigt>(v.MapDelete("/{id:guid}/elemente/{elementId:guid}", async (Guid id, Guid elementId, IHandler<UebungselementLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new UebungselementLoeschenBefehl(id, elementId), ct)).AlsAntwort()),
            "UebungselementLoeschen", "Übungselement löschen; nicht freigegeben und ohne Bezüge anderer Elemente.");

        // ---------- Übung im Einsatz ----------
        var u = mandant.MapGroup("/einsaetze/{einsatzId:guid}/uebung").WithTags("Planungen")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<UebungsstandDto>(u.MapGet(string.Empty, async (Guid einsatzId, HttpContext http, IHandler<UebungsstandAbfrage, UebungsstandDto> h, CancellationToken ct) =>
                (await h.Handle(new UebungsstandAbfrage(Akteur(http), einsatzId), ct)).AlsAntwort()),
            "UebungsstandAbfragen", "Übung im Einsatz; gibt fällige Elemente automatisch frei, die Elemente sieht nur die Übungsleitung (UE-02, UE-03).");

        Doku<UebungselementDto>(u.MapPost("/elemente/{elementId:guid}/freigabe", async (Guid einsatzId, Guid elementId, ElementfreigabeAnfrage daten, HttpContext http, IHandler<ElementFreigebenBefehl, UebungselementDto> h, CancellationToken ct) =>
                (await h.Handle(new ElementFreigebenBefehl(Akteur(http), einsatzId, elementId, daten), ct)).AlsAntwort()),
            "UebungselementFreigeben", "Element als Übungsleitung freigeben; die Meldung geht als Nachricht an alle (UE-03).");

        // ---------- Mitglieder ----------
        var m = mandant.MapGroup("/planungen").WithTags("Planungen")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<MeinePlanungenDto>(m.MapGet(string.Empty, async (HttpContext http, IHandler<MeinePlanungenAbfrage, MeinePlanungenDto> h, CancellationToken ct) =>
                (await h.Handle(new MeinePlanungenAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "MeinePlanungenAbfragen", "Startbare Planungen der Übungsleitung und Übungsplan mit Anmeldung (UE-04, UE-07, UE-08).");

        Doku<Erledigt>(m.MapPut("/{id:guid}/anmeldung", async (Guid id, PlanungsanmeldungAnfrage daten, HttpContext http, IHandler<PlanungsanmeldungBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PlanungsanmeldungBefehl(id, Akteur(http), daten), ct)).AlsAntwort()),
            "PlanungsanmeldungSetzen", "Anmelden, abmelden (mit Bemerkung) oder die Antwort zurückziehen (UE-08).");

        Doku<IReadOnlyList<PartnerplanungDto>>(m.MapGet("/partner", async (HttpContext http, IHandler<PartnerplanungenAbfrage, IReadOnlyList<PartnerplanungDto>> h, CancellationToken ct) =>
                (await h.Handle(new PartnerplanungenAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "PartnerplanungenAbfragen", "Gemeinsame Übungen von Partnerorganisationen, in denen die Person zur Übungsleitung gehört (PO-10, nur lesend).");

        Doku<PlanungGestartetDto>(m.MapPost("/{id:guid}/start", async (Guid id, HttpContext http, IHandler<PlanungStartenBefehl, PlanungGestartetDto> h, CancellationToken ct) =>
                (await h.Handle(new PlanungStartenBefehl(id, Akteur(http)), ct)).AlsAntwort()),
            "PlanungStarten", "Planung als Übungsleitung starten; alarmiert das Aufgebot bzw. die Angemeldeten (UE-04, UE-05, UE-09).");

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

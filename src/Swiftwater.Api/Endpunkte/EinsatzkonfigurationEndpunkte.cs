using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Einsatzkonfiguration.Application;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Einsatztypen, Funktionen, Einrückoptionen, Spezialrollen und Vorlagen Externe (Etappe 3).</summary>
internal static class EinsatzkonfigurationEndpunkte
{
    public static IEndpointRouteBuilder MapEinsatzkonfigurationEndpunkte(this IEndpointRouteBuilder app)
    {
        var gruppe = app.MapMandantGruppe().WithTags("Einsatzkonfiguration")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
        var einstellen = Policies.Recht(Rechte.EinsatzEinstellen);
        // Checklisten brauchen Einsatztypen und Spezialrollen zur Auswahl (CL-03).
        var lesen = Policies.Recht(Rechte.EinsatzEinstellen, Rechte.FunktionenEinstellen, Rechte.ChecklistenVerwalten);

        gruppe.MapGet("/einsatzkonfiguration", async (IHandler<KonfigurationAbfrage, EinsatzkonfigurationDto> handler, CancellationToken ct) =>
                (await handler.Handle(new KonfigurationAbfrage(), ct)).AlsAntwort())
            .WithName("EinsatzkonfigurationAbfragen")
            .WithSummary("Einsatztypen, Einrückoptionen, Spezialrollen, Einstellungen und Kataloge (Funktionen, Töne).")
            .Produces<EinsatzkonfigurationDto>()
            .RequireAuthorization(lesen);

        gruppe.MapGet("/einsatztypen", async (HttpContext http, IHandler<MeineEinsatztypenAbfrage, IReadOnlyList<EinsatztypKurzDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new MeineEinsatztypenAbfrage(http.User.KontoId().Wert), ct)).AlsAntwort())
            .WithName("MeineEinsatztypenAbfragen")
            .WithSummary("Aktive Einsatztypen mit Startrecht und eingeschalteten Funktionen (FU-02), für die Einsatz-App.")
            .Produces<IReadOnlyList<EinsatztypKurzDto>>()
            .RequireAuthorization(Policies.Mitglied);

        gruppe.MapPost("/einsatztypen", async (EinsatztypSpeichernAnfrage daten, HttpContext http, IHandler<EinsatztypSpeichernBefehl, EinsatztypDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinsatztypSpeichernBefehl(http.User.KontoId().Wert, null, daten), ct)).AlsAntwort())
            .WithName("EinsatztypAnlegen")
            .WithSummary("Neuer Einsatztyp; mit Vorlage übernimmt er deren Funktionen, Gruppen und Startrollen.")
            .Produces<EinsatztypDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/einsatztypen/{id:guid}", async (Guid id, EinsatztypSpeichernAnfrage daten, HttpContext http, IHandler<EinsatztypSpeichernBefehl, EinsatztypDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinsatztypSpeichernBefehl(http.User.KontoId().Wert, id, daten), ct)).AlsAntwort())
            .WithName("EinsatztypAendern")
            .WithSummary("Einsatztyp ändern; fehlende Listen bleiben unverändert.")
            .Produces<EinsatztypDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/einsatztypen/{id:guid}/funktionen", async (Guid id, IReadOnlyList<string> funktionenAus, HttpContext http, IHandler<FunktionenSpeichernBefehl, EinsatztypDto> handler, CancellationToken ct) =>
                (await handler.Handle(new FunktionenSpeichernBefehl(http.User.KontoId().Wert, id, funktionenAus), ct)).AlsAntwort())
            .WithName("FunktionenSpeichern")
            .WithSummary("Ausgeschaltete Funktionen eines Einsatztyps (FU-03).")
            .Produces<EinsatztypDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(Policies.Recht(Rechte.FunktionenEinstellen));

        gruppe.MapDelete("/einsatztypen/{id:guid}", async (Guid id, HttpContext http, IHandler<EinsatztypEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new EinsatztypEntfernenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort())
            .WithName("EinsatztypEntfernen")
            .WithSummary("Einsatztyp löschen; bisherige Einsätze behalten Name und Farbe.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/einsatztypen/reihenfolge", async (ReihenfolgeAnfrage daten, IHandler<ReihenfolgeBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new ReihenfolgeBefehl(daten.Ids), ct)).AlsAntwort())
            .WithName("EinsatztypenOrdnen")
            .WithSummary("Reihenfolge der Einsatztypen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(einstellen);

        gruppe.MapPost("/einrueckoptionen", async (EinrueckoptionSpeichernAnfrage daten, HttpContext http, IHandler<EinrueckoptionSpeichernBefehl, EinrueckoptionDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinrueckoptionSpeichernBefehl(http.User.KontoId().Wert, null, daten), ct)).AlsAntwort())
            .WithName("EinrueckoptionAnlegen")
            .WithSummary("Neue Einrückoption (EI-05).")
            .Produces<EinrueckoptionDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/einrueckoptionen/{id:guid}", async (Guid id, EinrueckoptionSpeichernAnfrage daten, HttpContext http, IHandler<EinrueckoptionSpeichernBefehl, EinrueckoptionDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinrueckoptionSpeichernBefehl(http.User.KontoId().Wert, id, daten), ct)).AlsAntwort())
            .WithName("EinrueckoptionAendern")
            .WithSummary("Einrückoption ändern; je Kategorie bleibt eine aktiv.")
            .Produces<EinrueckoptionDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(einstellen);

        gruppe.MapPost("/spezialrollen", async (SpezialrolleSpeichernAnfrage daten, HttpContext http, IHandler<SpezialrolleSpeichernBefehl, SpezialrolleDto> handler, CancellationToken ct) =>
                (await handler.Handle(new SpezialrolleSpeichernBefehl(http.User.KontoId().Wert, null, daten), ct)).AlsAntwort())
            .WithName("SpezialrolleAnlegen")
            .WithSummary("Neue Spezialrolle (EI-09).")
            .Produces<SpezialrolleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/spezialrollen/{id:guid}", async (Guid id, SpezialrolleSpeichernAnfrage daten, HttpContext http, IHandler<SpezialrolleSpeichernBefehl, SpezialrolleDto> handler, CancellationToken ct) =>
                (await handler.Handle(new SpezialrolleSpeichernBefehl(http.User.KontoId().Wert, id, daten), ct)).AlsAntwort())
            .WithName("SpezialrolleAendern")
            .WithSummary("Spezialrolle ändern oder deaktivieren.")
            .Produces<SpezialrolleDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .RequireAuthorization(einstellen);

        gruppe.MapDelete("/einrueckoptionen/{id:guid}", async (Guid id, HttpContext http, IHandler<EinrueckoptionLoeschenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new EinrueckoptionLoeschenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort())
            .WithName("EinrueckoptionLoeschen")
            .WithSummary("Deaktivierte Einrückoption endgültig löschen (BE-13).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(einstellen)
            .RequireAuthorization(Policies.Recht(Rechte.EndgueltigLoeschen));

        gruppe.MapDelete("/spezialrollen/{id:guid}", async (Guid id, HttpContext http, IHandler<SpezialrolleLoeschenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new SpezialrolleLoeschenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort())
            .WithName("SpezialrolleLoeschen")
            .WithSummary("Deaktivierte Spezialrolle endgültig löschen (BE-13).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(einstellen)
            .RequireAuthorization(Policies.Recht(Rechte.EndgueltigLoeschen));

        gruppe.MapPut("/einsatzeinstellungen", async (EinsatzeinstellungenDto daten, HttpContext http, IHandler<EinsatzeinstellungenSpeichernBefehl, EinsatzeinstellungenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new EinsatzeinstellungenSpeichernBefehl(http.User.KontoId().Wert, daten), ct)).AlsAntwort())
            .WithName("EinsatzeinstellungenSpeichern")
            .WithSummary("Vorgabe-Ton und Rechte für Nachrichten in allen Einsätzen.")
            .Produces<EinsatzeinstellungenDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(einstellen);

        gruppe.MapGet("/vorlagen-externe", async (IHandler<VorlagenAbfrage, IReadOnlyList<VorlageExterneDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new VorlagenAbfrage(), ct)).AlsAntwort())
            .WithName("VorlagenExterneAbfragen")
            .WithSummary("Vorlagen für externe Einsatzkräfte, auch deaktivierte (EX-02).")
            .Produces<IReadOnlyList<VorlageExterneDto>>()
            .RequireAuthorization(Policies.Recht(Rechte.EinsatzEinstellen, Rechte.UebungenVorbereiten));

        gruppe.MapPost("/vorlagen-externe", async (VorlageExterneSpeichernAnfrage daten, HttpContext http, IHandler<VorlageSpeichernBefehl, VorlageExterneDto> handler, CancellationToken ct) =>
                (await handler.Handle(new VorlageSpeichernBefehl(http.User.KontoId().Wert, null, daten), ct)).AlsAntwort())
            .WithName("VorlageExterneAnlegen")
            .WithSummary("Neue Vorlage für externe Einsatzkräfte.")
            .Produces<VorlageExterneDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/vorlagen-externe/{id:guid}", async (Guid id, VorlageExterneSpeichernAnfrage daten, HttpContext http, IHandler<VorlageSpeichernBefehl, VorlageExterneDto> handler, CancellationToken ct) =>
                (await handler.Handle(new VorlageSpeichernBefehl(http.User.KontoId().Wert, id, daten), ct)).AlsAntwort())
            .WithName("VorlageExterneAendern")
            .WithSummary("Vorlage ändern oder deaktivieren.")
            .Produces<VorlageExterneDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(einstellen);

        gruppe.MapDelete("/vorlagen-externe/{id:guid}", async (Guid id, HttpContext http, IHandler<VorlageEntfernenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new VorlageEntfernenBefehl(http.User.KontoId().Wert, id), ct)).AlsAntwort())
            .WithName("VorlageExterneEntfernen")
            .WithSummary("Vorlage löschen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .RequireAuthorization(einstellen);

        gruppe.MapGet("/status-einstellungen", async (IHandler<StatusvorgabenAbfrage, StatusvorgabenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new StatusvorgabenAbfrage(), ct)).AlsAntwort())
            .WithName("StatusvorgabenAbfragen")
            .WithSummary("Statusliste, Eintreffzeit-Berechnung, Routing, Einstellungen je Einsatztyp und Ziele je Einrückoption (ST-01..13).")
            .Produces<StatusvorgabenDto>()
            .RequireAuthorization(einstellen);

        gruppe.MapPut("/status-einstellungen", async (StatusvorgabenDto daten, HttpContext http, IHandler<StatusvorgabenSpeichernBefehl, StatusvorgabenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new StatusvorgabenSpeichernBefehl(http.User.KontoId().Wert, daten), ct)).AlsAntwort())
            .WithName("StatusvorgabenSpeichern")
            .WithSummary("Statusmeldungen einstellen.")
            .Produces<StatusvorgabenDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(einstellen);

        gruppe.MapPost("/status-einstellungen/routing-test", async (RoutingTestAnfrage daten, HttpContext http, IHandler<RoutingTestBefehl, RoutingErgebnisDto> handler, CancellationToken ct) =>
                (await handler.Handle(new RoutingTestBefehl(http.User.KontoId().Wert, daten), ct)).AlsAntwort())
            .WithName("RoutingTesten")
            .WithSummary("Testfahrt Bern–Thun über den eingestellten Routing-Dienst (ST-04).")
            .Produces<RoutingErgebnisDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .RequireAuthorization(einstellen);

        return app;
    }
}

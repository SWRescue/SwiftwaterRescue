using Microsoft.AspNetCore.Mvc;
using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Infrastructure.Echtzeit;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.SharedKernel.Druck;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Einsatz-Kern: Alarmierung, Teilnahme, Leitung, Nachrichten, Rettlinge, Externe, Log, Push (Etappe 4).</summary>
internal static class EinsaetzeEndpunkte
{
    public static IEndpointRouteBuilder MapEinsaetzeEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();
        mandant.MapHub<EinsatzHub>(EinsatzHub.Pfad).RequireAuthorization(Policies.Mitglied);

        var g = mandant.WithTags("Einsatz")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        g.MapGet("/einsaetze", async (HttpContext http, IHandler<EinsaetzeAbfrage, IReadOnlyList<EinsatzKurzDto>> h, CancellationToken ct) =>
                (await h.Handle(new EinsaetzeAbfrage(Akteur(http)), ct)).AlsAntwort())
            .WithName("EinsaetzeAbfragen")
            .WithSummary("Laufende und in den letzten 24 Stunden beendete Einsätze, die man sehen darf (EI-17).")
            .Produces<IReadOnlyList<EinsatzKurzDto>>();

        g.MapGet("/einsatztypen/{id:guid}/aufgebot", async (Guid id, HttpContext http, IHandler<AufgebotOptionenAbfrage, AufgebotOptionenDto> h, CancellationToken ct) =>
                (await h.Handle(new AufgebotOptionenAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("AufgebotOptionenAbfragen")
            .WithSummary("Aufbietbare Gruppen und Personen mit Einsatzfähigkeit sowie mögliche Bezüge für den Start (EI-14, EI-15, EI-23).")
            .Produces<AufgebotOptionenDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/einsatztypen/{id:guid}/aufgebot/partner", async (Guid id, HttpContext http, IHandler<PartnerAufgebotAbfrage, IReadOnlyList<PartnerAufgebotDto>> h, CancellationToken ct) =>
                (await h.Handle(new PartnerAufgebotAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("PartnerAufgebotAbfragen")
            .WithSummary("Freigegebene Einsatzgruppen der Partnerorganisationen für den Typ; leer ohne Recht, alle aufzubieten (PO-03, PO-04).")
            .Produces<IReadOnlyList<PartnerAufgebotDto>>();

        g.MapPost("/einsaetze", async (EinsatzStartenAnfrage daten, HttpContext http, IHandler<EinsatzStartenBefehl, EinsatzKurzDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzStartenBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("EinsatzStarten")
            .WithSummary("Einsatz starten und alarmieren (EI-01, EI-02).")
            .Produces<EinsatzKurzDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapGet("/einsaetze/{id:guid}", async (Guid id, HttpContext http, IHandler<LageAbfrage, EinsatzLageDto> h, CancellationToken ct) =>
                (await h.Handle(new LageAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("LageAbfragen")
            .WithSummary("Ganzer Stand eines Einsatzes für die Einsatz-App; Daten ausgeschalteter Funktionen fehlen (FU-02).")
            .Produces<EinsatzLageDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/einsaetze/{id:guid}/gemeinsam/lage", async (Guid id, HttpContext http, IHandler<PartnerlageAbfrage, IReadOnlyList<PartnerlageDto>> h, CancellationToken ct) =>
                (await h.Handle(new PartnerlageAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("PartnerlageAbfragen")
            .WithSummary("Lage der Partnerorganisationen im gemeinsamen Einsatz, nur lesend; leer ohne gemeinsamen Einsatz (PO-06, PO-07).")
            .Produces<IReadOnlyList<PartnerlageDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/einsaetze/{id:guid}/log", async (Guid id, HttpContext http, IHandler<EinsatzlogAbfrage, IReadOnlyList<EinsatzlogDto>> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzlogAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("EinsatzlogAbfragen")
            .WithSummary("Einsatzlog (EI-24).")
            .Produces<IReadOnlyList<EinsatzlogDto>>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapGet("/einsaetze/{id:guid}/oeffentlich", async (Guid id, HttpContext http, IHandler<OeffentlichAbfrage, OeffentlichDto> h, CancellationToken ct) =>
                (await h.Handle(new OeffentlichAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("OeffentlichAbfragen")
            .WithSummary("Stand der öffentlichen Ansicht mit Link; nur Einsatzleitung (OE-01).")
            .Produces<OeffentlichDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/einsaetze/{id:guid}/oeffentlich", async (Guid id, OeffentlichAnfrage daten, HttpContext http, IHandler<OeffentlichBefehl, OeffentlichDto> h, CancellationToken ct) =>
                (await h.Handle(new OeffentlichBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .WithName("OeffentlichSetzen")
            .WithSummary("Öffentliche Ansicht ein- oder ausschalten, anonym und mit Einsatzlog; Ausschalten macht den Link ungültig (OE-01, OE-03).")
            .Produces<OeffentlichDto>()
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        // ---------- Öffentliche Ansicht (ohne Anmeldung, mit Token) ----------
        mandant.MapGet("/oeffentlich/{token}", async (string token, IHandler<OeffentlicheAnsichtAbfrage, OeffentlicheAnsichtDto> h, CancellationToken ct) =>
                (await h.Handle(new OeffentlicheAnsichtAbfrage(token), ct)).AlsAntwort())
            .AllowAnonymous()
            .WithTags("Oeffentlich")
            .WithName("OeffentlicheAnsichtAbfragen")
            .WithSummary("Öffentliche Ansicht: Lage ohne Benutzer-IDs, optional Einsatzlog; vor dem Start einer Übung «wartet», nach dem Ende «beendet» (OE-02 bis OE-05).")
            .Produces<OeffentlicheAnsichtDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        Befehl<AnnehmenAnfrage, AnnehmenBefehl, Erledigt>(g, "/einsaetze/{id:guid}/annehmen", "EinsatzAnnehmen",
            "Einsatz annehmen, Einrückoption wechseln oder aus einem anderen Einsatz wechseln (EI-04, EI-36).",
            (a, id, d) => new AnnehmenBefehl(a, id, d));
        Leer<AustretenBefehl>(g, "/einsaetze/{id:guid}/austreten", "EinsatzAustreten", "Aus dem Einsatz austreten (EI-11).",
            (a, id) => new AustretenBefehl(a, id));
        Leer<BeendenBefehl>(g, "/einsaetze/{id:guid}/beenden", "EinsatzBeenden", "Einsatz beenden; nur Einsatzleitung (EI-12).",
            (a, id) => new BeendenBefehl(a, id));
        Befehl<NachbietenAnfrage, NachbietenBefehl, Erledigt>(g, "/einsaetze/{id:guid}/nachbieten", "Nachbieten",
            "Weitere Gruppen oder Personen aufbieten; nur Einsatzleitung (EI-21).",
            (a, id, d) => new NachbietenBefehl(a, id, d));
        Befehl<BeitrittAnfrage, BeitrittBefehl, Erledigt>(g, "/einsaetze/{id:guid}/beitritt", "BeitrittErlauben",
            "Beitritt für alle Mitglieder erlauben oder wieder auf Aufgebotene beschränken (EI-28).",
            (a, id, d) => new BeitrittBefehl(a, id, d.Erlaubt));
        Befehl<AufzeichnungAnfrage, AufzeichnungSteuernBefehl, Erledigt>(g, "/einsaetze/{id:guid}/aufzeichnung", "AufzeichnungSteuern",
            "Aufzeichnung starten, pausieren, fortsetzen oder beenden (start, pause, fortsetzen, stopp); nur Einsatzleitung (AR-02).",
            (a, id, d) => new AufzeichnungSteuernBefehl(a, id, d.Aktion));

        g.MapPut("/einsaetze/{id:guid}/einsatzkraefte/{konto:guid}/rolle", async (Guid id, Guid konto, SpezialrolleAnfrage daten, HttpContext http, IHandler<SpezialrolleSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new SpezialrolleSetzenBefehl(Akteur(http), id, konto, daten.SpezialrolleId), ct)).AlsAntwort())
            .WithName("SpezialrolleSetzen")
            .WithSummary("Spezialrolle einer Einsatzkraft setzen oder entfernen; nur Einsatzleitung (EI-09).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapDelete("/einsaetze/{id:guid}/einsatzkraefte/{konto:guid}", async (Guid id, Guid konto, HttpContext http, IHandler<EinsatzkraftEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzkraftEntfernenBefehl(Akteur(http), id, konto), ct)).AlsAntwort())
            .WithName("EinsatzkraftEntfernen")
            .WithSummary("Einsatzkraft aus dem Einsatz entfernen; nur Einsatzleitung (EI-13).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/einsaetze/{id:guid}/status", async (Guid id, StatusSetzenAnfrage daten, HttpContext http, IHandler<StatusSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new StatusSetzenBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .WithName("StatusSetzen")
            .WithSummary("Eigenen Status setzen oder «Eintreffen in X min» angeben; für andere nur Einsatzleitung (ST-05, ST-06).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPut("/einsaetze/{id:guid}/ziel", async (Guid id, ZielSetzenAnfrage daten, HttpContext http, IHandler<ZielSetzenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ZielSetzenBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .WithName("ZielSetzen")
            .WithSummary("Neues Ziel: Einsatzleitung für alle, die Person selbst nur Punkt (Navigation) und kein Ziel (ST-08).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/standort", async (StandortAnfrage daten, HttpContext http, IHandler<StandortBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new StandortBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("StandortMelden")
            .WithSummary("Eigenen Standort an den Einsatz melden, an dem man teilnimmt (EI-05); erkennt Fahrten (EK-05).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        g.MapPost("/suchgebiet-erreicht", async (HttpContext http, IHandler<SuchgebietErreichtBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new SuchgebietErreichtBefehl(Akteur(http)), ct)).AlsAntwort())
            .WithName("SuchgebietErreicht")
            .WithSummary("Das Gerät meldet, dass die Person das Suchgebiet erreicht hat; einmal je Teilnahme im Einsatzlog (EK-06).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        Befehl<NachrichtAnfrage, NachrichtSendenBefehl, NachrichtDto>(g, "/einsaetze/{id:guid}/nachrichten", "NachrichtSenden",
            "Nachricht an Teilnehmende; alle sehen sie, benachrichtigt werden die Empfänger (NA-01).",
            (a, id, d) => new NachrichtSendenBefehl(a, id, d));
        Befehl<GemeinsamNachrichtAnfrage, GemeinsamSchreibenBefehl, GemeinsamNachrichtDto>(g, "/einsaetze/{id:guid}/gemeinsam/nachrichten", "GemeinsamSchreiben",
            "Nachricht in den gemeinsamen Kanal mit den Partnerorganisationen, ohne Benachrichtigung (PO-09).",
            (a, id, d) => new GemeinsamSchreibenBefehl(a, id, d));
        Befehl<GelesenAnfrage, GelesenBefehl, Erledigt>(g, "/einsaetze/{id:guid}/gelesen", "NachrichtenGelesen",
            "Nachrichten bis zu diesem Zeitpunkt als gelesen markieren (NA-03).",
            (a, id, d) => new GelesenBefehl(a, id, d.Bis));

        Befehl<RettlingAnfrage, RettlingSpeichernBefehl, RettlingDto>(g, "/einsaetze/{id:guid}/rettlinge", "RettlingErfassen",
            "Rettling (vermisste Person) erfassen (RE-01).", (a, id, d) => new RettlingSpeichernBefehl(a, id, null, d));
        g.MapPut("/einsaetze/{id:guid}/rettlinge/{rid:guid}", async (Guid id, Guid rid, RettlingAnfrage daten, HttpContext http, IHandler<RettlingSpeichernBefehl, RettlingDto> h, CancellationToken ct) =>
                (await h.Handle(new RettlingSpeichernBefehl(Akteur(http), id, rid, daten), ct)).AlsAntwort())
            .WithName("RettlingAendern").WithSummary("Angaben eines Rettlings ändern (RE-01).")
            .Produces<RettlingDto>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/einsaetze/{id:guid}/rettlinge/{rid:guid}/fundort", async (Guid id, Guid rid, OrtAnfrage daten, HttpContext http, IHandler<FundortBefehl, RettlingDto> h, CancellationToken ct) =>
                (await h.Handle(new FundortBefehl(Akteur(http), id, rid, daten), ct)).AlsAntwort())
            .WithName("FundortSetzen").WithSummary("Fundort setzen oder entfernen (RE-02).")
            .Produces<RettlingDto>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapPut("/einsaetze/{id:guid}/rettlinge/{rid:guid}/gerettet", async (Guid id, Guid rid, GerettetAnfrage daten, HttpContext http, IHandler<GerettetBefehl, RettlingDto> h, CancellationToken ct) =>
                (await h.Handle(new GerettetBefehl(Akteur(http), id, rid, daten.Gerettet), ct)).AlsAntwort())
            .WithName("GerettetSetzen").WithSummary("Rettling als gerettet markieren oder zurücksetzen (RE-03).")
            .Produces<RettlingDto>().ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/einsaetze/{id:guid}/rettlinge/{rid:guid}", async (Guid id, Guid rid, HttpContext http, IHandler<RettlingEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new RettlingEntfernenBefehl(Akteur(http), id, rid), ct)).AlsAntwort())
            .WithName("RettlingEntfernen").WithSummary("Rettling entfernen; nur Einsatzleitung.")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        Befehl<ExterneAnfrage, ExterneSpeichernBefehl, ExterneDto>(g, "/einsaetze/{id:guid}/externe", "ExterneErfassen",
            "Externe Einsatzkraft erfassen, optional aus einer Vorlage; nur Einsatzleitung (EX-01, EX-02).",
            (a, id, d) => new ExterneSpeichernBefehl(a, id, null, d));
        g.MapPut("/einsaetze/{id:guid}/externe/{xid:guid}", async (Guid id, Guid xid, ExterneAnfrage daten, HttpContext http, IHandler<ExterneSpeichernBefehl, ExterneDto> h, CancellationToken ct) =>
                (await h.Handle(new ExterneSpeichernBefehl(Akteur(http), id, xid, daten), ct)).AlsAntwort())
            .WithName("ExterneAendern").WithSummary("Externe Einsatzkraft ändern; nur Einsatzleitung.")
            .Produces<ExterneDto>().ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status404NotFound);
        g.MapDelete("/einsaetze/{id:guid}/externe/{xid:guid}", async (Guid id, Guid xid, HttpContext http, IHandler<ExterneEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ExterneEntfernenBefehl(Akteur(http), id, xid), ct)).AlsAntwort())
            .WithName("ExterneEntfernen").WithSummary("Externe Einsatzkraft entfernen; nur Einsatzleitung.")
            .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/einsaetze/{id:guid}/lagebild/pdf", async (Guid id, LagebildPdfAnfrage daten, HttpContext http, IHandler<LagebildPdfBefehl, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new LagebildPdfBefehl(Akteur(http), id, daten), ct)))
            .WithName("LagebildErstellen")
            .WithSummary("Lagebild als PDF für die Übergabe an Partner; nur Einsatzleitung, Funktion «sitrep» (LO-21).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        g.MapPost("/testalarm", async (TestalarmAnfrage daten, HttpContext http, IHandler<TestalarmBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new TestalarmBefehl(Akteur(http), daten.Stufe, daten.VerzoegerungSekunden ?? 0), ct)).AlsAntwort())
            .WithName("TestalarmSenden")
            .WithSummary("Testalarm an sich selbst in der gewählten Stufe, sofort oder nach einer Wartezeit bis 60 s (EI-42).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        g.MapDelete("/testalarm", async (HttpContext http, IHandler<TestalarmAbbrechenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new TestalarmAbbrechenBefehl(Akteur(http)), ct)).AlsAntwort())
            .WithName("TestalarmAbbrechen")
            .WithSummary("Geplanten Testalarm der Person abbrechen (EI-42).")
            .Produces(StatusCodes.Status204NoContent);

        var push = app.MapGroup("/api/push").WithTags("Push");
        push.MapGet("/konfiguration", async (IHandler<PushKonfigurationAbfrage, PushKonfigurationDto> h, CancellationToken ct) =>
                (await h.Handle(new PushKonfigurationAbfrage(), ct)).AlsAntwort())
            .WithName("PushKonfigurationAbfragen")
            .WithSummary("Öffentliche Firebase-Konfiguration für Web-Push; Aktiv = false, wenn Push nicht eingerichtet ist.")
            .Produces<PushKonfigurationDto>()
            .AllowAnonymous();
        push.MapPost("/geraete", async (PushGeraetAnfrage daten, HttpContext http, IHandler<PushGeraetAnmeldenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PushGeraetAnmeldenBefehl(Akteur(http), http.User.SitzungId(), daten), ct)).AlsAntwort())
            .WithName("PushGeraetAnmelden")
            .WithSummary("Gerät oder Browser für Push anmelden (EI-03); gilt für alle Organisationen des Kontos.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
        push.MapPost("/geraete/abmelden", async (PushGeraetAnfrage daten, HttpContext http, IHandler<PushGeraetAbmeldenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new PushGeraetAbmeldenBefehl(Akteur(http), daten.Token), ct)).AlsAntwort())
            .WithName("PushGeraetAbmelden")
            .WithSummary("Gerät von Push abmelden, z. B. beim Abmelden der Person.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status401Unauthorized);
        // ---------- Aufzeichnung und Replay in der Verwaltung (AR-04, AR-05) ----------
        var auswertung = mandant.MapGroup("/verwaltung/aufzeichnungen").WithTags("Einsatz")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        auswertung.MapGet(string.Empty, async (IHandler<AufzeichnungenAbfrage, IReadOnlyList<AufgezeichneterEinsatzDto>> h, CancellationToken ct) =>
                (await h.Handle(new AufzeichnungenAbfrage(), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.AlleEinsaetzeAuswerten))
            .WithName("AufzeichnungenAbfragen")
            .WithSummary("Einsätze mit Aufzeichnung, neuste zuerst (AR-04).")
            .Produces<IReadOnlyList<AufgezeichneterEinsatzDto>>();

        auswertung.MapGet("/{id:guid}", async (Guid id, IHandler<ReplayAbfrage, ReplayDto> h, CancellationToken ct) =>
                (await h.Handle(new ReplayAbfrage(id), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.AlleEinsaetzeAuswerten))
            .WithName("ReplayAbfragen")
            .WithSummary("Spuren, Zeiträume, Lage und Log eines aufgezeichneten Einsatzes für das Replay (AR-04).")
            .Produces<ReplayDto>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        auswertung.MapDelete("/{id:guid}", async (Guid id, HttpContext http, IHandler<AufzeichnungLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                Antwort(await h.Handle(new AufzeichnungLoeschenBefehl(Akteur(http), id), ct)))
            .RequireAuthorization(Policies.Recht(Rechte.EndgueltigLoeschen))
            .WithName("AufzeichnungLoeschen")
            .WithSummary("Aufzeichnung eines Einsatzes löschen; Log und übrige Daten bleiben (AR-05).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // ---------- Statistik (LO-02, LO-05) ----------
        var statistik = mandant.MapGroup("/verwaltung/statistik").WithTags("Einsatz")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        statistik.MapGet("/einsaetze", async ([FromQuery] DateTimeOffset? von, [FromQuery] DateTimeOffset? bis, [FromQuery] Guid[]? typ, [FromQuery] string? art, IHandler<EinsatzstatistikAbfrage, EinsatzstatistikDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzstatistikAbfrage(new StatistikFilter(von, bis, typ, art, null)), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.AlleEinsaetzeAuswerten, Rechte.ReviewsErstellen, Rechte.ReviewsFreigeben, Rechte.ArchivExportieren))
            .WithName("EinsatzstatistikAbfragen")
            .WithSummary("Beendete Einsätze und Kennzahlen je Einsatztyp mit dem Zustand des After Action Review, gefiltert nach Alarmzeit, Typ und Art (LO-02); auch mit den Rechten des Review und des Einsatzarchivs (LO-22).")
            .Produces<EinsatzstatistikDto>();

        statistik.MapGet("/personen", async ([FromQuery] DateTimeOffset? von, [FromQuery] DateTimeOffset? bis, [FromQuery] Guid[]? typ, [FromQuery] string? art, [FromQuery] Guid? einsatz, IHandler<PersonenstatistikAbfrage, PersonenstatistikDto> h, CancellationToken ct) =>
                (await h.Handle(new PersonenstatistikAbfrage(new StatistikFilter(von, bis, typ, art, einsatz)), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.AlleEinsaetzeAuswerten))
            .WithName("PersonenstatistikAbfragen")
            .WithSummary("Statistik pro Person mit Teilnahmen pro Monat (LO-05).")
            .Produces<PersonenstatistikDto>();

        // ---------- Einstellung «Meine Einsätze» (LO-04, LO-12) ----------
        var einsicht = mandant.MapGroup("/verwaltung/einsicht").WithTags("Einsatz")
            .RequireAuthorization(Policies.Recht(Rechte.EinsichtEinstellen))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        einsicht.MapGet(string.Empty, async (IHandler<EinsichtAbfrage, EinsichtDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsichtAbfrage(), ct)).AlsAntwort())
            .WithName("EinsichtAbfragen")
            .WithSummary("Was Einsatzkräfte unter «Meine Einsätze» sehen (LO-04, LO-12).")
            .Produces<EinsichtDto>();

        einsicht.MapPut(string.Empty, async (EinsichtDto daten, HttpContext http, IHandler<EinsichtSpeichernBefehl, EinsichtDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsichtSpeichernBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("EinsichtSpeichern")
            .WithSummary("Einsicht und Knöpfe unter «Meine Einsätze» einstellen (LO-04, LO-12).")
            .Produces<EinsichtDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // ---------- Anonymisierung (LO-07 bis LO-10, LO-23) ----------
        var anon = mandant.MapGroup("/verwaltung/anonymisierung").WithTags("Einsatz")
            .RequireAuthorization(Policies.Recht(Rechte.Anonymisieren))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        anon.MapGet(string.Empty, async (IHandler<AnonymisierungAbfrage, AnonymisierungDto> h, CancellationToken ct) =>
                (await h.Handle(new AnonymisierungAbfrage(), ct)).AlsAntwort())
            .WithName("AnonymisierungAbfragen")
            .WithSummary("Stufen, Fristen je Einsatztyp und Sicherung vor dem Anonymisieren (LO-07, LO-10, LO-23).")
            .Produces<AnonymisierungDto>();

        anon.MapPut(string.Empty, async (AnonymisierungSpeichernDto daten, HttpContext http, IHandler<AnonymisierungSpeichernBefehl, AnonymisierungDto> h, CancellationToken ct) =>
                (await h.Handle(new AnonymisierungSpeichernBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("AnonymisierungSpeichern")
            .WithSummary("Angebotene Stufen, Fristen und Sicherung einstellen (LO-07, LO-10, LO-23).")
            .Produces<AnonymisierungDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        anon.MapGet("/einsaetze", async ([FromQuery] DateTimeOffset? von, [FromQuery] DateTimeOffset? bis, [FromQuery] Guid[]? typ, [FromQuery] string? art, IHandler<AnonymisierbareAbfrage, IReadOnlyList<AnonymisierbarerEinsatzDto>> h, CancellationToken ct) =>
                (await h.Handle(new AnonymisierbareAbfrage(new StatistikFilter(von, bis, typ, art, null)), ct)).AlsAntwort())
            .WithName("AnonymisierbareEinsaetzeAbfragen")
            .WithSummary("Beendete Einsätze mit erledigten und offenen Stufen (LO-07, LO-08).")
            .Produces<IReadOnlyList<AnonymisierbarerEinsatzDto>>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        anon.MapPost("/anwenden", async (AnonymisierenDto daten, HttpContext http, IHandler<AnonymisierenBefehl, AnonymisierungsergebnisDto> h, CancellationToken ct) =>
                (await h.Handle(new AnonymisierenBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("Anonymisieren")
            .WithSummary("Stufen auf einen oder mehrere beendete Einsätze anwenden; endgültige Stufen sind nicht umkehrbar (LO-07, LO-08).")
            .Produces<AnonymisierungsergebnisDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        anon.MapPost("/aufheben", async (AnzeigeAufhebenDto daten, HttpContext http, IHandler<AnzeigeAufhebenBefehl, AnonymisierungsergebnisDto> h, CancellationToken ct) =>
                (await h.Handle(new AnzeigeAufhebenBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("AnonymisierteAnzeigeAufheben")
            .WithSummary("Stufe «Anzeige» aufheben; Log und Replay zeigen wieder Namen (LO-08).")
            .Produces<AnonymisierungsergebnisDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // ---------- Meine Einsätze (LO-04, LO-06) ----------
        var meine = mandant.MapGroup("/meine/einsaetze").WithTags("Einsatz")
            .RequireAuthorization(Policies.Mitglied)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        meine.MapGet(string.Empty, async (HttpContext http, IHandler<MeineEinsaetzeAbfrage, MeineEinsaetzeDto> h, CancellationToken ct) =>
                (await h.Handle(new MeineEinsaetzeAbfrage(Akteur(http)), ct)).AlsAntwort())
            .WithName("MeineEinsaetzeAbfragen")
            .WithSummary("Eigene beendete Einsätze und die sichtbaren Knöpfe (LO-04, LO-12).")
            .Produces<MeineEinsaetzeDto>();

        meine.MapGet("/statistik", async ([FromQuery] DateTimeOffset? von, [FromQuery] DateTimeOffset? bis, [FromQuery] Guid[]? typ, [FromQuery] string? art, HttpContext http, IHandler<MeineStatistikAbfrage, PersonenstatistikDto> h, CancellationToken ct) =>
                (await h.Handle(new MeineStatistikAbfrage(Akteur(http), new StatistikFilter(von, bis, typ, art, null)), ct)).AlsAntwort())
            .WithName("MeineStatistikAbfragen")
            .WithSummary("Eigene Statistik, auch wenn die Einsicht ausgeschaltet ist (LO-06).")
            .Produces<PersonenstatistikDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        meine.MapGet("/{id:guid}/log", async (Guid id, HttpContext http, IHandler<MeinLogAbfrage, IReadOnlyList<EinsatzlogDto>> h, CancellationToken ct) =>
                (await h.Handle(new MeinLogAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("MeinLogAbfragen")
            .WithSummary("Einsatzlog eines eigenen beendeten Einsatzes, je nach Einstellung anonym (LO-04).")
            .Produces<IReadOnlyList<EinsatzlogDto>>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        meine.MapGet("/{id:guid}/replay", async (Guid id, HttpContext http, IHandler<MeinReplayAbfrage, ReplayDto> h, CancellationToken ct) =>
                (await h.Handle(new MeinReplayAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("MeinReplayAbfragen")
            .WithSummary("Replay eines eigenen beendeten Einsatzes, je nach Einstellung anonym (LO-04).")
            .Produces<ReplayDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);


        // ---------- After Action Review (LO-11, LO-13 bis LO-15) ----------
        var einrichtung = mandant.MapGroup("/verwaltung/review-einrichtung").WithTags("Review")
            .RequireAuthorization(Policies.Recht(Rechte.ReviewEinrichten))
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        einrichtung.MapGet(string.Empty, async (IHandler<RevieweinrichtungAbfrage, RevieweinrichtungDto> h, CancellationToken ct) =>
                (await h.Handle(new RevieweinrichtungAbfrage(), ct)).AlsAntwort())
            .WithName("RevieweinrichtungAbfragen")
            .WithSummary("Titel, Logo, Abschnitte, Felder und erlaubte Dokumente des After Action Review (LO-13).")
            .Produces<RevieweinrichtungDto>();

        einrichtung.MapPut(string.Empty, async (RevieweinrichtungDto daten, HttpContext http, IHandler<RevieweinrichtungSpeichernBefehl, RevieweinrichtungDto> h, CancellationToken ct) =>
                (await h.Handle(new RevieweinrichtungSpeichernBefehl(Akteur(http), daten), ct)).AlsAntwort())
            .WithName("RevieweinrichtungSpeichern")
            .WithSummary("Einrichtung speichern; neue Felder ohne Kennung erhalten eine nie wieder vergebene (LO-13).")
            .Produces<RevieweinrichtungDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        var review = mandant.MapGroup("/verwaltung/reviews/{id:guid}").WithTags("Review")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
        var lesen = Policies.Recht(Rechte.ReviewsErstellen, Rechte.ReviewsFreigeben, Rechte.AlleEinsaetzeAuswerten);

        review.MapGet(string.Empty, async (Guid id, HttpContext http, IHandler<ReviewAbfrage, ReviewDto> h, CancellationToken ct) =>
                (await h.Handle(new ReviewAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .RequireAuthorization(lesen)
            .WithName("ReviewAbfragen")
            .WithSummary("After Action Review eines beendeten Einsatzes mit Einsatzdaten; 409, wenn gesichert oder gesperrt (LO-11, LO-15).")
            .Produces<ReviewDto>();

        review.MapPut(string.Empty, async (Guid id, ReviewSpeichernDto daten, HttpContext http, IHandler<ReviewSpeichernBefehl, ReviewDto> h, CancellationToken ct) =>
                (await h.Handle(new ReviewSpeichernBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen))
            .WithName("ReviewSpeichern")
            .WithSummary("Werte speichern, auf Wunsch zugleich freigeben (Recht «freigeben»); nicht bei freigegebenen (LO-13).")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        review.MapPost("/status", async (Guid id, ReviewStatusDto daten, HttpContext http, IHandler<ReviewStatusBefehl, ReviewDto> h, CancellationToken ct) =>
                (await h.Handle(new ReviewStatusBefehl(Akteur(http), id, daten.Status), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen, Rechte.ReviewsFreigeben))
            .WithName("ReviewStatusSetzen")
            .WithSummary("In Arbeit, freigegeben oder nicht relevant; Freigeben und Zurücknehmen nur mit «freigeben».")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        review.MapPost("/bilder", async (Guid id, ReviewbildNeuDto daten, HttpContext http, IHandler<ReviewbildHinzufuegenBefehl, ReviewbildDto> h, CancellationToken ct) =>
                (await h.Handle(new ReviewbildHinzufuegenBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen))
            .WithName("ReviewbildHinzufuegen")
            .WithSummary("Bild (PNG oder JPEG bis 3 MB, höchstens 50 je Review) in ein Bildfeld oder einen mehrzeiligen Text.")
            .Produces<ReviewbildDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        review.MapPut("/bilder/{bild:guid}", async (Guid id, Guid bild, ReviewbildBeschriftungDto daten, HttpContext http, IHandler<ReviewbildAendernBefehl, ReviewbildDto> h, CancellationToken ct) =>
                (await h.Handle(new ReviewbildAendernBefehl(Akteur(http), id, bild, daten.Beschriftung), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen))
            .WithName("ReviewbildBeschriften")
            .WithSummary("Beschriftung eines Bildes ändern.")
            .Produces<ReviewbildDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        review.MapDelete("/bilder/{bild:guid}", async (Guid id, Guid bild, HttpContext http, IHandler<ReviewbildEntfernenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new ReviewbildEntfernenBefehl(Akteur(http), id, bild), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen))
            .WithName("ReviewbildEntfernen")
            .WithSummary("Bild entfernen, samt seinen Marken im Text.")
            .Produces(StatusCodes.Status204NoContent);

        review.MapGet("/bilder/{bild:guid}", async (Guid id, Guid bild, HttpContext http, IHandler<ReviewbildAbfrage, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new ReviewbildAbfrage(Akteur(http), id, bild), ct)))
            .RequireAuthorization(lesen)
            .WithName("ReviewbildAbrufen")
            .WithSummary("Inhalt eines Bildes.")
            .Produces<byte[]>(StatusCodes.Status200OK, "image/png", "image/jpeg");

        review.MapGet("/dokument", async (Guid id, [FromQuery] string format, [FromQuery] bool? anonym, [FromQuery] string? sprache, HttpContext http, IHandler<ReviewDokumentAbfrage, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new ReviewDokumentAbfrage(Akteur(http), id, format, anonym == true, sprache), ct)))
            .RequireAuthorization(lesen)
            .WithName("ReviewDokumentAbrufen")
            .WithSummary("Word (format=docx) oder PDF (format=pdf), sofern für den Zustand erlaubt; Namen auf Wunsch anonym (LO-13).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")
            .ProducesProblem(StatusCodes.Status400BadRequest);

        review.MapGet("/gesichert", async (Guid id, IHandler<ReviewsicherungAbfrage, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new ReviewsicherungAbfrage(id), ct)))
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsGesichertAbrufen))
            .WithName("ReviewsicherungAbrufen")
            .WithSummary("Vor der Anonymisierung gesichertes PDF (LO-11).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf");

        meine.MapGet("/{id:guid}/review", async (Guid id, HttpContext http, IHandler<MeinReviewAbfrage, ReviewDto> h, CancellationToken ct) =>
                (await h.Handle(new MeinReviewAbfrage(Akteur(http), id), ct)).AlsAntwort())
            .WithName("MeinReviewAbfragen")
            .WithSummary("Freigegebenes After Action Review eines eigenen Einsatzes, Namen gemäss Einsicht (LO-12).")
            .Produces<ReviewDto>()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        meine.MapGet("/{id:guid}/review/bilder/{bild:guid}", async (Guid id, Guid bild, HttpContext http, IHandler<MeinReviewbildAbfrage, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new MeinReviewbildAbfrage(Akteur(http), id, bild), ct)))
            .WithName("MeinReviewbildAbrufen")
            .WithSummary("Bild eines freigegebenen eigenen Review.")
            .Produces<byte[]>(StatusCodes.Status200OK, "image/png", "image/jpeg")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        meine.MapGet("/{id:guid}/review/dokument", async (Guid id, [FromQuery] string format, [FromQuery] string? sprache, HttpContext http, IHandler<MeinReviewDokumentAbfrage, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new MeinReviewDokumentAbfrage(Akteur(http), id, format, sprache), ct)))
            .WithName("MeinReviewDokumentAbrufen")
            .WithSummary("Word oder PDF eines freigegebenen eigenen Review, ohne Rückfrage (LO-13).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf", "application/vnd.openxmlformats-officedocument.wordprocessingml.document")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

        meine.MapGet("/{id:guid}/review/gesichert", async (Guid id, HttpContext http, IHandler<MeineReviewsicherungAbfrage, Dokumentdatei> h, CancellationToken ct) =>
                Datei(await h.Handle(new MeineReviewsicherungAbfrage(Akteur(http), id), ct)))
            .WithName("MeineReviewsicherungAbrufen")
            .WithSummary("Gesichertes PDF eines eigenen Einsatzes mit dem Recht «Gesicherte After Action Reviews abrufen» (LO-14).")
            .Produces<byte[]>(StatusCodes.Status200OK, "application/pdf")
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        // ---------- Einsatzfeedback und AAR-Arbeitsplatz (LO-17 bis LO-19) ----------
        review.MapGet("/feedback", async (Guid id, [FromQuery] bool? anonym, HttpContext http, IHandler<FeedbackAbfrage, FeedbackDto> h, CancellationToken ct) =>
                (await h.Handle(new FeedbackAbfrage(Akteur(http), id, anonym == true), ct)).AlsAntwort())
            .RequireAuthorization(lesen)
            .WithName("FeedbackAbfragen")
            .WithSummary("Anfrage und Antworten des Einsatzfeedbacks; Namen auf Wunsch anonym (LO-17, LO-19).")
            .Produces<FeedbackDto>();

        review.MapPost("/feedback", async (Guid id, FeedbackAnfordernDto daten, HttpContext http, IHandler<FeedbackAnfordernBefehl, FeedbackAngefordertDto> h, CancellationToken ct) =>
                (await h.Handle(new FeedbackAnfordernBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen))
            .WithName("FeedbackAnfordern")
            .WithSummary("Feedback anfordern oder an alle ohne Antwort erinnern, mit neuer Frist (LO-17).")
            .Produces<FeedbackAngefordertDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        review.MapPost("/feedback/schliessen", async (Guid id, HttpContext http, IHandler<FeedbackSchliessenBefehl, FeedbackDto> h, CancellationToken ct) =>
                (await h.Handle(new FeedbackSchliessenBefehl(Akteur(http), id), ct)).AlsAntwort())
            .RequireAuthorization(Policies.Recht(Rechte.ReviewsErstellen))
            .WithName("FeedbackSchliessen")
            .WithSummary("Feedback abschliessen; erneut anfordern öffnet wieder (LO-17).")
            .Produces<FeedbackDto>();

        review.MapGet("/log", async (Guid id, IHandler<ReviewlogAbfrage, IReadOnlyList<EinsatzlogDto>> h, CancellationToken ct) =>
                (await h.Handle(new ReviewlogAbfrage(id), ct)).AlsAntwort())
            .RequireAuthorization(lesen)
            .WithName("ReviewlogAbfragen")
            .WithSummary("Einsatzlog für den AAR-Arbeitsplatz; anonym ab der Stufe «Anzeige» (LO-19).")
            .Produces<IReadOnlyList<EinsatzlogDto>>();

        meine.MapGet("/feedback", async (HttpContext http, IHandler<MeineFeedbacksAbfrage, MeineFeedbacksDto> h, CancellationToken ct) =>
                (await h.Handle(new MeineFeedbacksAbfrage(Akteur(http)), ct)).AlsAntwort())
            .WithName("MeineFeedbacksAbfragen")
            .WithSummary("Offene Feedback-Anfragen an mich, auch ohne Einsicht in eigene Einsätze (LO-17).")
            .Produces<MeineFeedbacksDto>();

        meine.MapPut("/{id:guid}/feedback", async (Guid id, MeinFeedbackSpeichernDto daten, HttpContext http, IHandler<MeinFeedbackSpeichernBefehl, MeinFeedbackDto> h, CancellationToken ct) =>
                (await h.Handle(new MeinFeedbackSpeichernBefehl(Akteur(http), id, daten), ct)).AlsAntwort())
            .WithName("MeinFeedbackSpeichern")
            .WithSummary("Eigene Antwort speichern, änderbar bis zur Frist (LO-17).")
            .Produces<MeinFeedbackDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        return app;
    }

    private static IResult Datei(Result<Dokumentdatei> r) =>
        r.IstErfolg ? TypedResults.File(r.Wert.Daten, r.Wert.Inhaltstyp, r.Wert.Dateiname) : ResultAntworten.AlsProblem(r.Fehler);

    private static Guid Akteur(HttpContext http) => http.User.KontoId().Wert;

    /// <summary>Erledigt als 204, sonst 200 mit Inhalt; im generischen Aufruf wählt der Compiler sonst immer 200.</summary>
    private static IResult Antwort<T>(Result<T> ergebnis) => ergebnis is Result<Erledigt> erledigt ? erledigt.AlsAntwort() : ergebnis.AlsAntwort();

    private static void Befehl<TDaten, TBefehl, TAntwort>(RouteGroupBuilder g, string pfad, string name, string text, Func<Guid, Guid, TDaten, TBefehl> befehl)
        where TBefehl : notnull =>
        g.MapPost(pfad, async (Guid id, TDaten daten, HttpContext http, IHandler<TBefehl, TAntwort> h, CancellationToken ct) =>
                Antwort(await h.Handle(befehl(Akteur(http), id, daten), ct)))
            .WithName(name)
            .WithSummary(text)
            .Produces(typeof(TAntwort) == typeof(Erledigt) ? StatusCodes.Status204NoContent : StatusCodes.Status200OK,
                typeof(TAntwort) == typeof(Erledigt) ? null : typeof(TAntwort))
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);

    private static void Leer<TBefehl>(RouteGroupBuilder g, string pfad, string name, string text, Func<Guid, Guid, TBefehl> befehl)
        where TBefehl : notnull =>
        g.MapPost(pfad, async (Guid id, HttpContext http, IHandler<TBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(befehl(Akteur(http), id), ct)).AlsAntwort())
            .WithName(name)
            .WithSummary(text)
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict);
}

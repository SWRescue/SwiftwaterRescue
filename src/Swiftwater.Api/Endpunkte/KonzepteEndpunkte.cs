using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Api.Mandanten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Konzepte.Application;
using Swiftwater.Konzepte.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Einsatzkonzepte: Verwaltung und Laden im Einsatz (Etappe 8, KZ-01 bis KZ-11).</summary>
internal static class KonzepteEndpunkte
{
    public static IEndpointRouteBuilder MapKonzepteEndpunkte(this IEndpointRouteBuilder app)
    {
        var mandant = app.MapMandantGruppe();

        // ---------- Verwaltung ----------
        var v = mandant.MapGroup("/verwaltung/konzepte").WithTags("Konzepte")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Recht(Rechte.EinsatzkonzepteVerwalten));

        Doku<KonzepteVerwaltungDto>(v.MapGet(string.Empty, async (HttpContext http, IHandler<KonzepteAbfrage, KonzepteVerwaltungDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzepteAbfrage(Akteur(http)), ct)).AlsAntwort()),
            "KonzepteAbfragen", "Einsatzkonzepte mit Statistik, Verhalten je Einsatztyp und Auswahl für das Formular (KZ-01, KZ-04).");

        Doku<KonzeptDto>(v.MapPost(string.Empty, async (KonzeptAnfrage daten, IHandler<KonzeptNeuBefehl, KonzeptDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptNeuBefehl(daten), ct)).AlsAntwort()),
            "KonzeptAnlegen", "Einsatzkonzept anlegen (KZ-01 bis KZ-03).");

        Doku<KonzeptDto>(v.MapPut("/{id:guid}", async (Guid id, KonzeptAnfrage daten, IHandler<KonzeptAendernBefehl, KonzeptDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptAendernBefehl(id, daten), ct)).AlsAntwort()),
            "KonzeptAendern", "Einsatzkonzept ändern.");

        Doku<KonzeptDto>(v.MapPost("/{id:guid}/kopie", async (Guid id, IHandler<KonzeptKopierenBefehl, KonzeptDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptKopierenBefehl(id), ct)).AlsAntwort()),
            "KonzeptKopieren", "Einsatzkonzept kopieren; die Kopie ist deaktiviert.");

        Doku<KonzeptDto>(v.MapPut("/{id:guid}/aktiv", async (Guid id, KonzeptAktivAnfrage daten, IHandler<KonzeptAktivBefehl, KonzeptDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptAktivBefehl(id, daten.Aktiv), ct)).AlsAntwort()),
            "KonzeptAktivSetzen", "Einsatzkonzept aktivieren oder deaktivieren (KZ-10).");

        Doku<Erledigt>(v.MapPost("/{id:guid}/verschieben", async (Guid id, KonzeptVerschiebenAnfrage daten, IHandler<KonzeptVerschiebenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptVerschiebenBefehl(id, daten.Richtung), ct)).AlsAntwort()),
            "KonzeptVerschieben", "Einsatzkonzept in der Liste verschieben.");

        Doku<Erledigt>(v.MapDelete("/{id:guid}", async (Guid id, HttpContext http, IHandler<KonzeptLoeschenBefehl, Erledigt> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptLoeschenBefehl(Akteur(http), id), ct)).AlsAntwort()),
            "KonzeptLoeschen", "Einsatzkonzept löschen; schon geladene nur mit dem Recht «endgültig löschen» (KZ-10).");

        Doku<KonzepttypDto>(v.MapPut("/typen/{einsatztypId:guid}", async (Guid einsatztypId, KonzepttypAnfrage daten, IHandler<KonzepttypBefehl, KonzepttypDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzepttypBefehl(einsatztypId, daten), ct)).AlsAntwort()),
            "KonzepttypSpeichern", "Verhalten der Einsatzkonzepte bei einem Einsatztyp (KZ-04, KZ-08).");

        Doku<IReadOnlyList<KonzeptquelleDto>>(v.MapGet("/quellen", async (IHandler<KonzeptquellenAbfrage, IReadOnlyList<KonzeptquelleDto>> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptquellenAbfrage(), ct)).AlsAntwort()),
            "KonzeptquellenAbfragen", "Einsätze und Übungen für «Aus Einsatz übernehmen» (KZ-10).");

        Doku<KonzeptAnfrage>(v.MapGet("/quellen/{einsatzId:guid}", async (Guid einsatzId, IHandler<AusEinsatzAbfrage, KonzeptAnfrage> h, CancellationToken ct) =>
                (await h.Handle(new AusEinsatzAbfrage(einsatzId), ct)).AlsAntwort()),
            "KonzeptAusEinsatz", "Entwurf aus der Lage eines Einsatzes; wird erst mit «Speichern» angelegt (KZ-10).");

        // ---------- Im Einsatz ----------
        var e = mandant.MapGroup("/einsaetze/{einsatzId:guid}/konzepte").WithTags("Konzepte")
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .RequireAuthorization(Policies.Mitglied);

        Doku<EinsatzkonzepteDto>(e.MapGet(string.Empty, async (Guid einsatzId, HttpContext http, IHandler<EinsatzkonzepteAbfrage, EinsatzkonzepteDto> h, CancellationToken ct) =>
                (await h.Handle(new EinsatzkonzepteAbfrage(Akteur(http), einsatzId), ct)).AlsAntwort()),
            "EinsatzkonzepteAbfragen", "Einsatzkonzepte des Einsatzes; prüft die PLS, schlägt vor, lädt automatisch und sendet Aufträge (KZ-04 bis KZ-07).");

        Doku<EinsatzkonzepteDto>(e.MapPost("/{konzeptId:guid}/laden", async (Guid einsatzId, Guid konzeptId, KonzeptLadenAnfrage daten, HttpContext http, IHandler<KonzeptLadenBefehl, EinsatzkonzepteDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptLadenBefehl(Akteur(http), einsatzId, konzeptId, daten), ct)).AlsAntwort()),
            "KonzeptLaden", "Gewählte Elemente laden; geladene kommen nicht doppelt (KZ-05, Einsatzleitung).");

        Doku<EinsatzkonzepteDto>(e.MapPost("/{konzeptId:guid}/offen", async (Guid einsatzId, Guid konzeptId, KonzeptOffeneAnfrage daten, HttpContext http, IHandler<KonzeptOffeneBefehl, EinsatzkonzepteDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptOffeneBefehl(Akteur(http), einsatzId, konzeptId, daten), ct)).AlsAntwort()),
            "KonzeptOffeneErledigen", "Offene Nachrichten, Zuteilungen und Nachbieten auslösen oder verwerfen (KZ-07, Einsatzleitung).");

        Doku<EinsatzkonzepteDto>(e.MapPost("/{konzeptId:guid}/entfernen", async (Guid einsatzId, Guid konzeptId, HttpContext http, IHandler<KonzeptEntfernenBefehl, EinsatzkonzepteDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptEntfernenBefehl(Akteur(http), einsatzId, konzeptId), ct)).AlsAntwort()),
            "KonzeptEntfernen", "Geladenes Konzept entfernen (KZ-09, Einsatzleitung).");

        Doku<EinsatzkonzepteDto>(e.MapPost("/{konzeptId:guid}/verwerfen", async (Guid einsatzId, Guid konzeptId, HttpContext http, IHandler<KonzeptVorschlagVerwerfenBefehl, EinsatzkonzepteDto> h, CancellationToken ct) =>
                (await h.Handle(new KonzeptVorschlagVerwerfenBefehl(Akteur(http), einsatzId, konzeptId), ct)).AlsAntwort()),
            "KonzeptVorschlagVerwerfen", "Vorschlag wegklicken; er kommt nicht wieder (KZ-04, Einsatzleitung).");

        Doku<EinsatzkonzepteDto>(e.MapPost("/{konzeptId:guid}/anschluss", async (Guid einsatzId, Guid konzeptId, HttpContext http, IHandler<AnschlussBefehl, EinsatzkonzepteDto> h, CancellationToken ct) =>
                (await h.Handle(new AnschlussBefehl(Akteur(http), einsatzId, konzeptId), ct)).AlsAntwort()),
            "KonzeptAnschluss", "Das Suchgebiet erreicht den Geltungsbereich: Anschlusskonzept vorschlagen (KZ-08, Einsatzleitung).");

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

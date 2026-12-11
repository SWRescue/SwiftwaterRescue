using Microsoft.AspNetCore.Mvc;
using Swiftwater.Api.Anmeldung;
using Swiftwater.Api.Fehlerbehandlung;
using Swiftwater.Identitaet.Application.Konten;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Api.Endpunkte;

/// <summary>Anmeldung, Sitzungen, eigenes Konto, Passwort und Zwei-Faktor-Anmeldung (KO-01 bis KO-14).</summary>
internal static class KontoEndpunkte
{
    public static IEndpointRouteBuilder MapKontoEndpunkte(this IEndpointRouteBuilder app)
    {
        var offen = app.MapGroup("/api/konto").WithTags("Konto").AllowAnonymous();

        offen.MapPost("/anmelden", async (AnmeldenAnfrage daten, HttpContext http, IHandler<AnmeldenBefehl, AnmeldungDto> handler, CancellationToken ct) =>
                (await handler.Handle(new AnmeldenBefehl(daten, http.Ip()), ct)).AlsAntwort())
            .WithName("Anmelden")
            .WithSummary("Anmelden mit Anmeldename oder E-Mail und Passwort; mit Zwei-Faktor-Anmeldung folgt ein zweiter Schritt.")
            .Produces<AnmeldungDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        offen.MapPost("/anmelden/zwei-faktor", async (ZweiFaktorAnmeldenAnfrage daten, HttpContext http, IHandler<ZweiFaktorAnmeldenBefehl, TokenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ZweiFaktorAnmeldenBefehl(daten, http.Ip()), ct)).AlsAntwort())
            .WithName("ZweiFaktorAnmelden")
            .WithSummary("Zweiter Anmeldeschritt: Code aus der Authenticator-App oder Wiederherstellungscode.")
            .Produces<TokenDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        offen.MapPost("/erneuern", async (ErneuernAnfrage daten, IHandler<ErneuernBefehl, TokenDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ErneuernBefehl(daten.Erneuerungstoken), ct)).AlsAntwort())
            .WithName("Erneuern")
            .WithSummary("Neues Zugriffstoken; das Erneuerungstoken wird dabei ersetzt.")
            .Produces<TokenDto>()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status409Conflict);

        offen.MapPost("/passwort-vergessen", async (PasswortVergessenAnfrage daten, HttpContext http, IHandler<PasswortVergessenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new PasswortVergessenBefehl(daten.AnmeldenameOderEmail, http.Ip()), ct)).AlsAntwort())
            .WithName("PasswortVergessen")
            .WithSummary("Schickt einen Link zum Setzen eines neuen Passworts, falls das Konto eine E-Mail-Adresse hat. Antwortet immer gleich.")
            .Produces(StatusCodes.Status204NoContent);

        offen.MapPost("/passwort-neu", async (PasswortNeuAnfrage daten, IHandler<PasswortNeuBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new PasswortNeuBefehl(daten), ct)).AlsAntwort())
            .WithName("PasswortNeu")
            .WithSummary("Neues Passwort mit dem Link aus der E-Mail; beendet alle Sitzungen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        // Mit offenem Passwortwechsel erlaubt: sonst käme niemand zu einem eigenen Passwort.
        var konto = app.MapGroup("/api/konto").WithTags("Konto").RequireAuthorization(Policies.Konto)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        konto.MapPost("/abmelden", async (HttpContext http, IHandler<AbmeldenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new AbmeldenBefehl(http.User.SitzungId()), ct)).AlsAntwort())
            .WithName("Abmelden")
            .WithSummary("Beendet die Sitzung dieses Geräts.")
            .Produces(StatusCodes.Status204NoContent);

        konto.MapGet("/ich", async (HttpContext http, IHandler<IchAbfrage, IchDto> handler, CancellationToken ct) =>
                (await handler.Handle(new IchAbfrage(http.User.KontoId()), ct)).AlsAntwort())
            .WithName("IchAbfragen")
            .WithSummary("Eigenes Konto mit Organisationen und offenen Einladungen.")
            .Produces<IchDto>();

        konto.MapGet("/passwortregeln", async (HttpContext http, IHandler<PasswortregelnAbfrage, PasswortregelnDto> handler, CancellationToken ct) =>
                (await handler.Handle(new PasswortregelnAbfrage(http.User.KontoId()), ct)).AlsAntwort())
            .WithName("PasswortregelnAbfragen")
            .WithSummary("Regeln für das eigene Passwort (die strengsten aller eigenen Organisationen).")
            .Produces<PasswortregelnDto>();

        konto.MapPost("/passwort", async (PasswortAendernAnfrage daten, HttpContext http, IHandler<PasswortAendernBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new PasswortAendernBefehl(http.User.KontoId(), http.User.SitzungId(), daten, http.Ip()), ct)).AlsAntwort())
            .WithName("PasswortAendern")
            .WithSummary("Eigenes Passwort ändern.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        var angemeldet = app.MapGroup("/api/konto").WithTags("Konto").RequireAuthorization(Policies.Angemeldet)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        angemeldet.MapPost("/einladungen/{kennung}", async (string kennung, [FromQuery] bool annehmen, HttpContext http, IHandler<EinladungBeantwortenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new EinladungBeantwortenBefehl(http.User.KontoId(), kennung, annehmen), ct)).AlsAntwort())
            .WithName("EinladungBeantworten")
            .WithSummary("Einladung einer Organisation annehmen (annehmen=true) oder ablehnen.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        angemeldet.MapPut("/profil", async (ProfilAnfrage daten, HttpContext http, IHandler<ProfilAendernBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new ProfilAendernBefehl(http.User.KontoId(), daten), ct)).AlsAntwort())
            .WithName("ProfilAendern")
            .WithSummary("Name, E-Mail, Sprache und Einheit der Geschwindigkeiten ändern (KO-04, KO-09, ML-02).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);

        angemeldet.MapPut("/profilbild", async (ProfilbildAnfrage daten, HttpContext http, IHandler<ProfilbildBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new ProfilbildBefehl(http.User.KontoId(), daten.Bild), ct)).AlsAntwort())
            .WithName("ProfilbildSetzen")
            .WithSummary("Profilbild setzen (PNG, JPEG, WebP oder GIF als Data-URL) oder mit leerem Bild entfernen (KO-11).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest);

        angemeldet.MapGet("/sitzungen", async (HttpContext http, IHandler<SitzungenAbfrage, IReadOnlyList<SitzungDto>> handler, CancellationToken ct) =>
                (await handler.Handle(new SitzungenAbfrage(http.User.KontoId(), http.User.SitzungId()), ct)).AlsAntwort())
            .WithName("SitzungenAbfragen")
            .WithSummary("Angemeldete Browser und Apps des eigenen Kontos (KO-08).")
            .Produces<IReadOnlyList<SitzungDto>>();

        angemeldet.MapDelete("/sitzungen/{id:guid}", async (Guid id, HttpContext http, IHandler<SitzungBeendenBefehl, Erledigt> handler, CancellationToken ct) =>
                (await handler.Handle(new SitzungBeendenBefehl(http.User.KontoId(), id), ct)).AlsAntwort())
            .WithName("SitzungBeenden")
            .WithSummary("Ein angemeldetes Gerät abmelden (KO-08).")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        angemeldet.MapGet("/rechte", () => TypedResults.Ok(Rechtekatalog.Alle))
            .WithName("RechteAbfragen")
            .WithSummary("Alle Rechte mit Bereich, für die Rollenverwaltung.")
            .Produces<IReadOnlyList<RechtDto>>();

        angemeldet.MapPost("/zwei-faktor/einrichten", async (ZweiFaktorEinrichtenAnfrage daten, HttpContext http, IHandler<ZweiFaktorEinrichtenBefehl, ZweiFaktorSchluesselDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ZweiFaktorEinrichtenBefehl(http.User.KontoId(), daten.Passwort, http.Ip()), ct)).AlsAntwort())
            .WithName("ZweiFaktorEinrichten")
            .WithSummary("Neuer Schlüssel für die Authenticator-App; gilt erst nach der Bestätigung mit einem Code.")
            .Produces<ZweiFaktorSchluesselDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        angemeldet.MapPost("/zwei-faktor/bestaetigen", async (ZweiFaktorBestaetigenAnfrage daten, HttpContext http, IHandler<ZweiFaktorBestaetigenBefehl, WiederherstellungscodesDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ZweiFaktorBestaetigenBefehl(http.User.KontoId(), daten.Code, http.Ip()), ct)).AlsAntwort())
            .WithName("ZweiFaktorBestaetigen")
            .WithSummary("Schaltet die Zwei-Faktor-Anmeldung ein; liefert einmalig die Wiederherstellungscodes.")
            .Produces<WiederherstellungscodesDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        angemeldet.MapPost("/zwei-faktor/codes", async (ZweiFaktorPruefenAnfrage daten, HttpContext http, IHandler<ZweiFaktorAendernBefehl, WiederherstellungscodesDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ZweiFaktorAendernBefehl(http.User.KontoId(), daten, false, http.Ip()), ct)).AlsAntwort())
            .WithName("WiederherstellungscodesErneuern")
            .WithSummary("Neue Wiederherstellungscodes; die alten verfallen.")
            .Produces<WiederherstellungscodesDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        angemeldet.MapPost("/zwei-faktor/ausschalten", async (ZweiFaktorPruefenAnfrage daten, HttpContext http, IHandler<ZweiFaktorAendernBefehl, WiederherstellungscodesDto> handler, CancellationToken ct) =>
                (await handler.Handle(new ZweiFaktorAendernBefehl(http.User.KontoId(), daten, true, http.Ip()), ct)).AlsAntwort())
            .WithName("ZweiFaktorAusschalten")
            .WithSummary("Schaltet die Zwei-Faktor-Anmeldung aus (Passwort und Code nötig).")
            .Produces<WiederherstellungscodesDto>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        return app;
    }
}

using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Konten;

/// <summary>Erster Schritt der Anmeldung (KO-01, KO-12).</summary>
/// <param name="Daten">Angaben der Anmeldung.</param>
/// <param name="Ip">IP-Adresse für die Sperre je Adresse.</param>
public sealed record AnmeldenBefehl(AnmeldenAnfrage Daten, string? Ip);

public sealed class AnmeldenHandler(IKatalogSpeicher speicher, KontoDienste dienste, IAnmeldevorgaenge vorgaenge)
    : IHandler<AnmeldenBefehl, AnmeldungDto>
{
    public async Task<Result<AnmeldungDto>> Handle(AnmeldenBefehl anfrage, CancellationToken ct)
    {
        var daten = anfrage.Daten;
        var konto = string.IsNullOrWhiteSpace(daten.Anmeldename)
            ? null
            : await speicher.KontoNachAnmeldenameOderEmailAsync(daten.Anmeldename, ct);

        var geprueft = dienste.PasswortPruefen(konto, daten.Passwort, anfrage.Ip);
        if (!geprueft.IstErfolg || konto is null)
        {
            await speicher.SpeichernAsync(ct);
            return geprueft.Fehler ?? KontoDienste.FalscheAnmeldung;
        }

        // KO-10: Erfüllt das bestehende Passwort die geltenden Regeln nicht mehr, muss ein neues her.
        var regeln = await dienste.RegelnAsync(konto.Id, ct);
        if (regeln.BeiAnmeldungPruefen && !regeln.Pruefen(daten.Passwort, konto.Anmeldename).IstErfolg)
        {
            konto.PasswortWechselVerlangen();
        }

        var art = KontoDienste.Art(daten.Geraeteart);
        if (konto.ZweiFaktorAktiv)
        {
            await speicher.SpeichernAsync(ct);
            return new AnmeldungDto(null, vorgaenge.Beginnen(new Anmeldevorgang(konto.Id, art, daten.Geraet, daten.AppVersion)));
        }

        var token = dienste.SitzungBeginnen(konto, art, daten.Geraet, daten.AppVersion);
        await speicher.SpeichernAsync(ct);
        return new AnmeldungDto(token, null);
    }
}

/// <summary>Zweiter Schritt der Anmeldung mit Code (KO-14).</summary>
public sealed record ZweiFaktorAnmeldenBefehl(ZweiFaktorAnmeldenAnfrage Daten, string? Ip);

public sealed class ZweiFaktorAnmeldenHandler(IKatalogSpeicher speicher, KontoDienste dienste, IAnmeldevorgaenge vorgaenge)
    : IHandler<ZweiFaktorAnmeldenBefehl, TokenDto>
{
    private static readonly Fehler Abgelaufen =
        Fehler.NichtAngemeldet("zwei_faktor.vorgang_abgelaufen", "Die Anmeldung ist abgelaufen. Bitte nochmals anmelden.");

    public async Task<Result<TokenDto>> Handle(ZweiFaktorAnmeldenBefehl anfrage, CancellationToken ct)
    {
        var vorgang = vorgaenge.Lesen(anfrage.Daten.Vorgang ?? string.Empty);
        var konto = vorgang is null ? null : await speicher.KontoAsync(vorgang.KontoId, ct);
        if (vorgang is null || konto is null)
        {
            return Abgelaufen;
        }

        if (dienste.IstGesperrt(konto, anfrage.Ip))
        {
            vorgaenge.Beenden(anfrage.Daten.Vorgang!);
            return KontoDienste.Gesperrt;
        }

        if (!dienste.CodeVerwenden(konto, anfrage.Daten.Code))
        {
            dienste.CodeFehlversuch(konto, anfrage.Ip);
            await speicher.SpeichernAsync(ct);
            return KontoDienste.FalscherCode;
        }

        vorgaenge.Beenden(anfrage.Daten.Vorgang!);
        var token = dienste.SitzungBeginnen(konto, vorgang.Art, vorgang.Geraet, vorgang.AppVersion);
        await speicher.SpeichernAsync(ct);
        return token;
    }
}

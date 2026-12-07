using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Einmaltokens;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Konten;

/// <summary>Geltende Passwortregeln des angemeldeten Kontos (strengste seiner Organisationen).</summary>
public sealed record PasswortregelnAbfrage(KontoId KontoId);

public sealed class PasswortregelnAbfrageHandler(KontoDienste dienste) : IHandler<PasswortregelnAbfrage, PasswortregelnDto>
{
    public async Task<Result<PasswortregelnDto>> Handle(PasswortregelnAbfrage anfrage, CancellationToken ct)
    {
        var regeln = await dienste.RegelnAsync(anfrage.KontoId, ct);
        return new PasswortregelnDto(regeln.MinLaenge, regeln.Zeichenarten, regeln.NichtBenutzername, regeln.KeinHaeufiges, regeln.VerboteneBegriffe.Count > 0);
    }
}

/// <summary>Eigenes Passwort ändern mit dem aktuellen (KO-02); falsche Eingaben zählen als Fehlversuch (KO-12).</summary>
public sealed record PasswortAendernBefehl(KontoId KontoId, Guid SitzungId, PasswortAendernAnfrage Daten, string? Ip);

public sealed class PasswortAendernHandler(IKatalogSpeicher speicher, KontoDienste dienste, IPasswortHasher hasher)
    : IHandler<PasswortAendernBefehl, Erledigt>
{
    public static readonly Fehler AktuellFalsch =
        Fehler.Validierung("passwort.aktuell_falsch", "Das aktuelle Passwort ist falsch.");

    public static readonly Fehler Gleich =
        Fehler.Validierung("passwort.unveraendert", "Das neue Passwort muss sich vom bisherigen unterscheiden.");

    public async Task<Result<Erledigt>> Handle(PasswortAendernBefehl anfrage, CancellationToken ct)
    {
        var konto = await speicher.KontoAsync(anfrage.KontoId, ct);
        if (konto is null)
        {
            return KontoDienste.KontoFehlt;
        }

        var geprueft = dienste.PasswortPruefen(konto, anfrage.Daten.Aktuell, anfrage.Ip);
        if (!geprueft.IstErfolg)
        {
            await speicher.SpeichernAsync(ct);
            return geprueft.Fehler == KontoDienste.FalscheAnmeldung ? AktuellFalsch : geprueft.Fehler;
        }

        if (anfrage.Daten.Neu == anfrage.Daten.Aktuell)
        {
            return Gleich;
        }

        var regeln = await dienste.RegelnAsync(konto.Id, ct);
        var regelnOk = regeln.Pruefen(anfrage.Daten.Neu, konto.Anmeldename);
        if (!regelnOk.IstErfolg)
        {
            return regelnOk.Fehler;
        }

        konto.PasswortSetzen(hasher.Hashen(anfrage.Daten.Neu), wechselNoetig: false, dienste.Jetzt);
        if (anfrage.Daten.AndereAbmelden)
        {
            await dienste.AlleSitzungenBeendenAsync(konto.Id, ct, ausser: anfrage.SitzungId);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>
/// «Passwort vergessen»: Hat das Konto eine E-Mail-Adresse, kommt ein Link (1 Stunde gültig). Die Antwort ist
/// immer gleich, damit sich nicht herausfinden lässt, welche Konten es gibt.
/// </summary>
public sealed record PasswortVergessenBefehl(string? AnmeldenameOderEmail, string? Ip);

public sealed class PasswortVergessenHandler(
    IKatalogSpeicher speicher,
    IMailVersand mail,
    IIdentitaetEinstellungen einstellungen,
    IAnmeldebremse bremse,
    TimeProvider zeit) : IHandler<PasswortVergessenBefehl, Erledigt>
{
    /// <summary>Höchstens eine E-Mail je Konto in diesem Abstand.</summary>
    public static readonly TimeSpan Abstand = TimeSpan.FromMinutes(5);

    public async Task<Result<Erledigt>> Handle(PasswortVergessenBefehl anfrage, CancellationToken ct)
    {
        if (bremse.IstGesperrt(anfrage.Ip))
        {
            return KontoDienste.Gesperrt;
        }

        // Jede Anfrage zählt bei der Bremse je IP-Adresse; so lassen sich nicht beliebig viele E-Mails auslösen.
        bremse.Fehlversuch(anfrage.Ip);
        if (string.IsNullOrWhiteSpace(anfrage.AnmeldenameOderEmail) || einstellungen.WebAdresse is not { } web)
        {
            return Erledigt.Wert;
        }

        var konto = await speicher.KontoNachAnmeldenameOderEmailAsync(anfrage.AnmeldenameOderEmail, ct);
        if (konto is not { Aktiv: true, Email: { } email })
        {
            return Erledigt.Wert;
        }

        var jetzt = zeit.GetUtcNow();
        var letztes = await speicher.NeuestesEinmaltokenAsync(konto.Id, EinmaltokenZweck.PasswortZuruecksetzen, ct);
        if (letztes is not null && letztes.ErstelltAm + Abstand > jetzt)
        {
            return Erledigt.Wert;
        }

        var token = Geheimnisse.NeuerToken();
        speicher.Hinzufuegen(Einmaltoken.PasswortZuruecksetzen(konto.Id, Geheimnisse.Hash(token), jetzt));
        await speicher.SpeichernAsync(ct);

        var link = new Uri(web, $"passwort-neu?token={Uri.EscapeDataString(token)}");
        await mail.SendenAsync(
            new Mail(
                email,
                $"{einstellungen.Plattformname}: Passwort zurücksetzen",
                $"""
                Hallo {konto.Name}

                Für dein Konto «{konto.Anmeldename}» wurde ein neues Passwort angefordert. Über diesen Link
                kannst du innert einer Stunde ein neues Passwort setzen:

                {link}

                Hast du nichts angefordert, kannst du diese E-Mail ignorieren; dein Passwort bleibt unverändert.
                """),
            ct);
        return Erledigt.Wert;
    }
}

/// <summary>Neues Passwort mit dem Token aus der E-Mail; alle Geräte werden abgemeldet.</summary>
public sealed record PasswortNeuBefehl(PasswortNeuAnfrage Daten);

public sealed class PasswortNeuHandler(IKatalogSpeicher speicher, KontoDienste dienste, IPasswortHasher hasher)
    : IHandler<PasswortNeuBefehl, Erledigt>
{
    public static readonly Fehler TokenUngueltig =
        Fehler.Validierung("passwort.link_ungueltig", "Der Link ist abgelaufen oder wurde bereits verwendet.");

    public async Task<Result<Erledigt>> Handle(PasswortNeuBefehl anfrage, CancellationToken ct)
    {
        var token = string.IsNullOrWhiteSpace(anfrage.Daten.Token)
            ? null
            : await speicher.EinmaltokenAsync(Geheimnisse.Hash(anfrage.Daten.Token), ct);
        var konto = token is null ? null : await speicher.KontoAsync(token.KontoId, ct);
        if (token is null || konto is null || !token.IstGueltig(dienste.Jetzt) || token.Zweck != EinmaltokenZweck.PasswortZuruecksetzen)
        {
            return TokenUngueltig;
        }

        var regeln = await dienste.RegelnAsync(konto.Id, ct);
        var regelnOk = regeln.Pruefen(anfrage.Daten.Neu, konto.Anmeldename);
        if (!regelnOk.IstErfolg)
        {
            return regelnOk.Fehler;
        }

        token.Verwenden(dienste.Jetzt);
        konto.PasswortSetzen(hasher.Hashen(anfrage.Daten.Neu), wechselNoetig: false, dienste.Jetzt);
        await dienste.AlleSitzungenBeendenAsync(konto.Id, ct);
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

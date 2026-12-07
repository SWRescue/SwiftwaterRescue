using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Sitzungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>Gemeinsame Abläufe rund ums Konto: Passwort prüfen mit Sperre, Regeln, Sitzung beginnen.</summary>
public sealed class KontoDienste(
    IKatalogSpeicher speicher,
    IPasswortHasher hasher,
    IZugriffstokenDienst zugriffstoken,
    IAnmeldebremse bremse,
    TimeProvider zeit)
{
    public static readonly Fehler FalscheAnmeldung =
        Fehler.NichtAngemeldet("anmeldung.fehlgeschlagen", "Anmeldename oder Passwort ist falsch.");

    public static readonly Fehler Gesperrt =
        Fehler.ZuViele("anmeldung.gesperrt", "Zu viele Fehlversuche. Bitte in 15 Minuten nochmals versuchen.");

    public static readonly Fehler FalscherCode =
        Fehler.Validierung("zwei_faktor.code_falsch", "Der Code ist falsch oder wurde bereits verwendet.");

    public static readonly Fehler KontoFehlt =
        Fehler.NichtAngemeldet("anmeldung.noetig", "Bitte anmelden.");

    // Hash eines zufälligen Passworts: Unbekannte Anmeldenamen dauern so gleich lang wie falsche Passwörter (KO-12).
    private readonly Lazy<string> _attrappe = new(() => hasher.Hashen(Geheimnisse.NeuerToken()));

    public DateTimeOffset Jetzt => zeit.GetUtcNow();

    /// <summary>
    /// Prüft das Passwort mit Sperre je Konto und je IP-Adresse (KO-12). Zählt Fehlversuche am Konto;
    /// der Aufrufer speichert.
    /// </summary>
    public Result PasswortPruefen(Konto? konto, string? passwort, string? ip)
    {
        if (bremse.IstGesperrt(ip) || (konto is not null && konto.IstGesperrt(Jetzt)))
        {
            return Gesperrt;
        }

        var eingabe = passwort ?? string.Empty;
        if (konto?.PasswortHash is not { } hash || !konto.Aktiv)
        {
            hasher.Pruefen(_attrappe.Value, eingabe);
            bremse.Fehlversuch(ip);
            konto?.FehlversuchZaehlen(Jetzt);
            return FalscheAnmeldung;
        }

        var pruefung = hasher.Pruefen(hash, eingabe);
        if (pruefung == PasswortPruefung.Falsch)
        {
            bremse.Fehlversuch(ip);
            konto.FehlversuchZaehlen(Jetzt);
            return FalscheAnmeldung;
        }

        if (pruefung == PasswortPruefung.RichtigNeuHashen)
        {
            konto.PasswortHashErneuern(hasher.Hashen(eingabe));
        }

        return Result.Erfolg();
    }

    /// <summary>Falscher Code zählt wie ein falsches Passwort (KO-14).</summary>
    public void CodeFehlversuch(Konto konto, string? ip)
    {
        ArgumentNullException.ThrowIfNull(konto);
        bremse.Fehlversuch(ip);
        konto.FehlversuchZaehlen(Jetzt);
    }

    public bool IstGesperrt(Konto konto, string? ip) => bremse.IstGesperrt(ip) || konto.IstGesperrt(Jetzt);

    /// <summary>Prüft einen Code der Authenticator-App oder einen Wiederherstellungscode und verbraucht ihn.</summary>
    public bool CodeVerwenden(Konto konto, string? code)
    {
        ArgumentNullException.ThrowIfNull(konto);
        if (konto.TotpSchluessel is not { } schluessel)
        {
            return false;
        }

        if (Totp.Pruefen(schluessel, code, Jetzt) is { } schritt)
        {
            return konto.TotpSchrittVerwenden(schritt);
        }

        var wiederherstellung = Wiederherstellungscodes.Normalisieren(code);
        return wiederherstellung.Length > 0 && konto.CodeVerwenden(Geheimnisse.HashText(wiederherstellung));
    }

    /// <summary>Strengste Passwortregeln aller Organisationen des Kontos (ADR 0005); ohne Mitgliedschaft der Standard.</summary>
    public async Task<Passwortregeln> RegelnAsync(KontoId kontoId, CancellationToken ct)
    {
        var richtlinien = await RichtlinienAsync(kontoId, ct);
        return Passwortregeln.Strengste(richtlinien.Count == 0 ? [Passwortregeln.Standard] : richtlinien.Select(r => r.Regeln));
    }

    /// <summary>Richtlinien der aktiven Mitgliedschaften; fehlende Einträge als Standard.</summary>
    public async Task<IReadOnlyList<MandantRichtlinie>> RichtlinienAsync(KontoId kontoId, CancellationToken ct)
    {
        var mandanten = (await speicher.MitgliedschaftenAsync(kontoId, ct))
            .Where(m => m.Status == MitgliedschaftStatus.Aktiv)
            .Select(m => m.MandantId)
            .ToList();
        var vorhanden = await speicher.RichtlinienAsync(mandanten, ct);
        return [.. mandanten.Select(m => vorhanden.FirstOrDefault(r => r.Id == m) ?? MandantRichtlinie.Standard(m))];
    }

    /// <summary>Beginnt eine Sitzung für ein Gerät (KO-08) und stellt die ersten Token aus.</summary>
    public TokenDto SitzungBeginnen(Konto konto, Geraeteart art, string? geraet, string? appVersion)
    {
        ArgumentNullException.ThrowIfNull(konto);
        var erneuerungstoken = Geheimnisse.NeuerToken();
        var sitzung = Sitzung.Beginnen(konto.Id, art, geraet, appVersion, Geheimnisse.Hash(erneuerungstoken), Jetzt);
        speicher.Hinzufuegen(sitzung);
        konto.Angemeldet(Jetzt);
        return Token(konto.Id, sitzung, erneuerungstoken);
    }

    public TokenDto Token(KontoId kontoId, Sitzung sitzung, string erneuerungstoken)
    {
        ArgumentNullException.ThrowIfNull(sitzung);
        var (token, gueltigBis) = zugriffstoken.Ausstellen(kontoId, sitzung.Id);
        return new TokenDto(token, gueltigBis, erneuerungstoken, sitzung.Id);
    }

    /// <summary>
    /// Beendet alle Sitzungen eines Kontos, z. B. nach dem Zurücksetzen des Passworts (KO-03), auf Wunsch ohne
    /// die eigene (eigenes Passwort ändern, KO-08).
    /// </summary>
    public async Task AlleSitzungenBeendenAsync(KontoId kontoId, CancellationToken ct, Guid? ausser = null)
    {
        foreach (var sitzung in (await speicher.OffeneSitzungenAsync(kontoId, ct)).Where(s => s.Id != ausser))
        {
            sitzung.Beenden(Jetzt);
        }
    }

    public static Geraeteart Art(GeraeteartDto art) => art == GeraeteartDto.App ? Geraeteart.App : Geraeteart.Browser;
}

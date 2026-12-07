using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Konten;

/// <summary>Zwei-Faktor-Anmeldung einrichten, Schritt 1: Passwort, dann Schlüssel für die App (KO-14).</summary>
public sealed record ZweiFaktorEinrichtenBefehl(KontoId KontoId, string? Passwort, string? Ip);

public sealed class ZweiFaktorEinrichtenHandler(IKatalogSpeicher speicher, KontoDienste dienste, IIdentitaetEinstellungen einstellungen)
    : IHandler<ZweiFaktorEinrichtenBefehl, ZweiFaktorSchluesselDto>
{
    public async Task<Result<ZweiFaktorSchluesselDto>> Handle(ZweiFaktorEinrichtenBefehl anfrage, CancellationToken ct)
    {
        var konto = await speicher.KontoAsync(anfrage.KontoId, ct);
        if (konto is null)
        {
            return KontoDienste.KontoFehlt;
        }

        if (konto.ZweiFaktorAktiv)
        {
            return Fehler.Konflikt("zwei_faktor.bereits_aktiv", "Die Zwei-Faktor-Anmeldung ist bereits eingerichtet.");
        }

        var geprueft = dienste.PasswortPruefen(konto, anfrage.Passwort, anfrage.Ip);
        if (!geprueft.IstErfolg)
        {
            await speicher.SpeichernAsync(ct);
            return geprueft.Fehler == KontoDienste.FalscheAnmeldung ? PasswortAendernHandler.AktuellFalsch : geprueft.Fehler;
        }

        var schluessel = Totp.NeuerSchluessel();
        konto.ZweiFaktorVorbereiten(schluessel);
        await speicher.SpeichernAsync(ct);
        return new ZweiFaktorSchluesselDto(Totp.Lesbar(schluessel), Totp.Uri(einstellungen.Plattformname, konto.Anmeldename, schluessel));
    }
}

/// <summary>Schritt 2: erster Code aus der App; schaltet ein und liefert die Wiederherstellungscodes.</summary>
public sealed record ZweiFaktorBestaetigenBefehl(KontoId KontoId, string? Code, string? Ip);

public sealed class ZweiFaktorBestaetigenHandler(IKatalogSpeicher speicher, KontoDienste dienste)
    : IHandler<ZweiFaktorBestaetigenBefehl, WiederherstellungscodesDto>
{
    public async Task<Result<WiederherstellungscodesDto>> Handle(ZweiFaktorBestaetigenBefehl anfrage, CancellationToken ct)
    {
        var konto = await speicher.KontoAsync(anfrage.KontoId, ct);
        if (konto?.TotpSchluesselNeu is not { } schluessel)
        {
            return Fehler.Validierung("zwei_faktor.nicht_vorbereitet", "Bitte die Einrichtung neu beginnen.");
        }

        if (dienste.IstGesperrt(konto, anfrage.Ip))
        {
            return KontoDienste.Gesperrt;
        }

        if (Totp.Pruefen(schluessel, anfrage.Code, dienste.Jetzt) is not { } schritt)
        {
            dienste.CodeFehlversuch(konto, anfrage.Ip);
            await speicher.SpeichernAsync(ct);
            return KontoDienste.FalscherCode;
        }

        var (codes, hashes) = Wiederherstellungscodes.Erzeugen();
        konto.ZweiFaktorEinschalten(schritt, hashes);
        await speicher.SpeichernAsync(ct);
        return new WiederherstellungscodesDto(codes);
    }
}

/// <summary>Ausschalten oder neue Wiederherstellungscodes: nur mit Passwort und Code (KO-14).</summary>
public sealed record ZweiFaktorAendernBefehl(KontoId KontoId, ZweiFaktorPruefenAnfrage Daten, bool Ausschalten, string? Ip);

public sealed class ZweiFaktorAendernHandler(IKatalogSpeicher speicher, KontoDienste dienste)
    : IHandler<ZweiFaktorAendernBefehl, WiederherstellungscodesDto>
{
    public async Task<Result<WiederherstellungscodesDto>> Handle(ZweiFaktorAendernBefehl anfrage, CancellationToken ct)
    {
        var konto = await speicher.KontoAsync(anfrage.KontoId, ct);
        if (konto is not { ZweiFaktorAktiv: true })
        {
            return Fehler.Validierung("zwei_faktor.nicht_aktiv", "Die Zwei-Faktor-Anmeldung ist nicht eingerichtet.");
        }

        var geprueft = dienste.PasswortPruefen(konto, anfrage.Daten.Passwort, anfrage.Ip);
        if (!geprueft.IstErfolg)
        {
            await speicher.SpeichernAsync(ct);
            return geprueft.Fehler == KontoDienste.FalscheAnmeldung ? PasswortAendernHandler.AktuellFalsch : geprueft.Fehler;
        }

        if (!dienste.CodeVerwenden(konto, anfrage.Daten.Code))
        {
            dienste.CodeFehlversuch(konto, anfrage.Ip);
            await speicher.SpeichernAsync(ct);
            return KontoDienste.FalscherCode;
        }

        IReadOnlyList<string> codes = [];
        if (anfrage.Ausschalten)
        {
            konto.ZweiFaktorAusschalten();
        }
        else
        {
            (codes, var hashes) = Wiederherstellungscodes.Erzeugen();
            konto.CodesErsetzen(hashes);
        }

        await speicher.SpeichernAsync(ct);
        return new WiederherstellungscodesDto(codes);
    }
}

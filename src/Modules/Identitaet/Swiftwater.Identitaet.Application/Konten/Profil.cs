using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Sitzungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Konten;

/// <summary>Name, E-Mail, Sprache und Einheit der Geschwindigkeiten ändern (KO-04, KO-09, ML-02).</summary>
public sealed record ProfilAendernBefehl(KontoId KontoId, ProfilAnfrage Daten);

public sealed class ProfilAendernHandler(IKatalogSpeicher speicher) : IHandler<ProfilAendernBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(ProfilAendernBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.KontoAsync(anfrage.KontoId, ct) is not { } konto)
        {
            return KontoDienste.KontoFehlt;
        }

        var email = string.IsNullOrWhiteSpace(anfrage.Daten.Email) ? null : anfrage.Daten.Email.Trim();
        if (email is not null
            && !string.Equals(Konto.Normalisieren(email), konto.NormalisierteEmail, StringComparison.Ordinal)
            && await speicher.EmailVergebenAsync(email, ct))
        {
            return Fehler.Konflikt("konto.email_vergeben", "Diese E-Mail-Adresse verwendet bereits ein anderes Konto.");
        }

        var angaben = konto.AngabenAendern(anfrage.Daten.Name, email);
        if (!angaben.IstErfolg)
        {
            return angaben.Fehler;
        }

        var einstellungen = konto.EinstellungenAendern(anfrage.Daten.Sprache, anfrage.Daten.Geschwindigkeit);
        if (!einstellungen.IstErfolg)
        {
            return einstellungen.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Profilbild setzen oder entfernen (KO-04, KO-11).</summary>
public sealed record ProfilbildBefehl(KontoId KontoId, string? Bild);

public sealed class ProfilbildHandler(IKatalogSpeicher speicher) : IHandler<ProfilbildBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(ProfilbildBefehl anfrage, CancellationToken ct)
    {
        if (await speicher.KontoAsync(anfrage.KontoId, ct) is not { } konto)
        {
            return KontoDienste.KontoFehlt;
        }

        var gesetzt = konto.ProfilbildSetzen(anfrage.Bild);
        if (!gesetzt.IstErfolg)
        {
            return gesetzt.Fehler;
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Angemeldete Geräte des Kontos (KO-08).</summary>
public sealed record SitzungenAbfrage(KontoId KontoId, Guid AktuelleSitzung);

public sealed class SitzungenAbfrageHandler(IKatalogSpeicher speicher, TimeProvider zeit) : IHandler<SitzungenAbfrage, IReadOnlyList<SitzungDto>>
{
    public async Task<Result<IReadOnlyList<SitzungDto>>> Handle(SitzungenAbfrage anfrage, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var sitzungen = await speicher.OffeneSitzungenAsync(anfrage.KontoId, ct);
        return Result.Erfolg<IReadOnlyList<SitzungDto>>(
        [
            .. sitzungen
                .Where(s => s.IstGueltig(jetzt))
                .OrderByDescending(s => s.Id == anfrage.AktuelleSitzung)
                .ThenByDescending(s => s.ZuletztVerwendetAm)
                .Select(s => new SitzungDto(
                    s.Id,
                    s.Art == Geraeteart.App ? GeraeteartDto.App : GeraeteartDto.Browser,
                    s.Geraet,
                    s.AppVersion,
                    s.ErstelltAm,
                    s.ZuletztVerwendetAm,
                    s.Id == anfrage.AktuelleSitzung)),
        ]);
    }
}

/// <summary>Ein angemeldetes Gerät abmelden (KO-08).</summary>
public sealed record SitzungBeendenBefehl(KontoId KontoId, Guid SitzungId);

public sealed class SitzungBeendenHandler(IKatalogSpeicher speicher, TimeProvider zeit) : IHandler<SitzungBeendenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(SitzungBeendenBefehl anfrage, CancellationToken ct)
    {
        var sitzung = await speicher.SitzungAsync(anfrage.SitzungId, ct);
        if (sitzung is null || sitzung.KontoId != anfrage.KontoId)
        {
            return Fehler.NichtGefunden("sitzung.nicht_gefunden", "Diese Anmeldung gibt es nicht.");
        }

        sitzung.Beenden(zeit.GetUtcNow());
        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

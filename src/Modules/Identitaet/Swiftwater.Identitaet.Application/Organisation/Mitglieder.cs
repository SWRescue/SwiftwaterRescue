using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>Personen der Organisation mit ihren Rollen.</summary>
public sealed record MitgliederAbfrage;

public sealed class MitgliederAbfrageHandler(IKatalogSpeicher katalog, IRollenSpeicher rollen, IMandantKontext mandant)
    : IHandler<MitgliederAbfrage, IReadOnlyList<MitgliedDto>>
{
    public async Task<Result<IReadOnlyList<MitgliedDto>>> Handle(MitgliederAbfrage anfrage, CancellationToken ct)
    {
        var mitgliedschaften = await katalog.MitgliedschaftenImMandantAsync(mandant.MandantId, ct);
        var konten = await katalog.KontenAsync([.. mitgliedschaften.Select(m => m.KontoId)], ct);
        var zuweisungen = await rollen.ZuweisungenAsync(ct);
        return Result.Erfolg<IReadOnlyList<MitgliedDto>>(
        [
            .. konten
                .OrderBy(k => k.Name, StringComparer.CurrentCulture)
                .Select(k => Mitglied.AlsDto(k, mitgliedschaften.First(m => m.KontoId == k.Id), zuweisungen)),
        ]);
    }
}

/// <summary>
/// Person aufnehmen: neues Konto mit vorläufigem Passwort, oder Einladung eines bestehenden Kontos, das annehmen
/// muss. Rollen nur im Rahmen der eigenen Rechte (BE-04), ohne Angabe die vorausgewählten (BE-05).
/// </summary>
public sealed record MitgliedAufnehmenBefehl(KontoId Akteur, MitgliedAufnehmenAnfrage Daten);

public sealed class MitgliedAufnehmenHandler(
    IKatalogSpeicher katalog,
    IRollenSpeicher rollen,
    IBerechtigungen berechtigungen,
    IMandantKontext mandant,
    KontoAnlage anlage) : IHandler<MitgliedAufnehmenBefehl, MitgliedDto>
{
    public async Task<Result<MitgliedDto>> Handle(MitgliedAufnehmenBefehl anfrage, CancellationToken ct)
    {
        var daten = anfrage.Daten;
        var akteur = await berechtigungen.ImMandantAsync(anfrage.Akteur.Wert, ct);
        var alleRollen = await rollen.RollenAsync(ct);
        var gewaehlt = daten.Rollen is { Count: > 0 }
            ? alleRollen.Where(r => daten.Rollen.Contains(r.Id)).ToList()
            : alleRollen.Where(r => r.Vorausgewaehlt).ToList();
        var rollenOk = Mitglied.RollenPruefen(akteur, daten.Rollen, gewaehlt);
        if (!rollenOk.IstErfolg)
        {
            return rollenOk.Fehler;
        }

        var bestehend = await katalog.KontoNachAnmeldenameOderEmailAsync(daten.Anmeldename ?? string.Empty, ct);
        Konto konto;
        Mitgliedschaft mitgliedschaft;
        if (bestehend is not null)
        {
            if (await katalog.MitgliedschaftAsync(bestehend.Id, mandant.MandantId, ct) is not null)
            {
                return Fehler.Konflikt("mitglied.bereits_mitglied", "Diese Person gehört bereits zur Organisation.");
            }

            konto = bestehend;
            mitgliedschaft = Mitgliedschaft.Einladung(konto.Id, mandant.MandantId, anlage.Jetzt);
        }
        else
        {
            var richtlinie = await katalog.RichtlinieAsync(mandant.MandantId, ct);
            var neu = await anlage.AnlegenAsync(daten.Anmeldename, daten.Name, daten.Email, daten.Passwort, richtlinie?.Regeln ?? Passwortregeln.Standard, ct);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            konto = neu.Wert;
            mitgliedschaft = Mitgliedschaft.Aktiv(konto.Id, mandant.MandantId, anlage.Jetzt);
        }

        katalog.Hinzufuegen(mitgliedschaft);
        await katalog.SpeichernAsync(ct);

        foreach (var rolle in gewaehlt)
        {
            rollen.Hinzufuegen(new Rollenzuweisung(konto.Id, rolle.Id));
        }

        await rollen.SpeichernAsync(ct);
        return Mitglied.AlsDto(konto, mitgliedschaft, await rollen.ZuweisungenAsync(konto.Id, ct));
    }
}

/// <summary>Rollen einer Person setzen (BE-01, BE-04); mindestens ein Systemadministrator bleibt (BE-03).</summary>
public sealed record RollenZuweisenBefehl(KontoId Akteur, KontoId KontoId, RollenZuweisenAnfrage Daten);

public sealed class RollenZuweisenHandler(IKatalogSpeicher katalog, IRollenSpeicher rollen, IBerechtigungen berechtigungen, IMandantKontext mandant)
    : IHandler<RollenZuweisenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(RollenZuweisenBefehl anfrage, CancellationToken ct)
    {
        var ziel = await Mitglied.ZielPruefenAsync(katalog, rollen, berechtigungen, mandant, anfrage.Akteur, anfrage.KontoId, nurAktiv: false, ct);
        if (!ziel.IstErfolg)
        {
            return ziel.Fehler;
        }

        var akteur = await berechtigungen.ImMandantAsync(anfrage.Akteur.Wert, ct);
        var alleRollen = await rollen.RollenAsync(ct);
        var gewuenscht = anfrage.Daten.Rollen ?? [];
        var gewaehlt = alleRollen.Where(r => gewuenscht.Contains(r.Id)).ToList();
        var rollenOk = Mitglied.RollenPruefen(akteur, gewuenscht, gewaehlt);
        if (!rollenOk.IstErfolg)
        {
            return rollenOk.Fehler;
        }

        var bisher = await rollen.ZuweisungenAsync(anfrage.KontoId, ct);
        var admin = alleRollen.FirstOrDefault(r => r.IstSystemadministrator);
        var verliertAdmin = admin is not null && bisher.Any(z => z.RolleId == admin.Id) && !gewaehlt.Contains(admin);
        if (verliertAdmin && !await AndererAdminAsync(admin!, anfrage.KontoId, ct))
        {
            return Fehler.Validierung("rolle.letzter_systemadministrator", "Mindestens eine aktive Person muss Systemadministrator bleiben.");
        }

        foreach (var zuweisung in bisher.Where(z => gewaehlt.All(r => r.Id != z.RolleId)))
        {
            rollen.Entfernen(zuweisung);
        }

        foreach (var rolle in gewaehlt.Where(r => bisher.All(z => z.RolleId != r.Id)))
        {
            rollen.Hinzufuegen(new Rollenzuweisung(anfrage.KontoId, rolle.Id));
        }

        await rollen.SpeichernAsync(ct);
        return Erledigt.Wert;
    }

    private async Task<bool> AndererAdminAsync(Benutzerrolle admin, KontoId ausser, CancellationToken ct)
    {
        var aktive = (await katalog.MitgliedschaftenImMandantAsync(mandant.MandantId, ct)).Where(m => m.IstAktiv).Select(m => m.KontoId).ToHashSet();
        return (await rollen.ZuweisungenAsync(ct)).Any(z => z.RolleId == admin.Id && z.KontoId != ausser && aktive.Contains(z.KontoId));
    }
}

/// <summary>
/// Passwort einer Person zurücksetzen (KO-03): Sie wird überall abgemeldet und muss beim nächsten Anmelden ein
/// eigenes setzen. Jede Organisation mit aktiver Mitgliedschaft darf das, im Rahmen der eigenen Rechte (BE-04).
/// </summary>
public sealed record PasswortZuruecksetzenBefehl(KontoId Akteur, KontoId KontoId, PasswortZuruecksetzenAnfrage Daten);

public sealed class PasswortZuruecksetzenHandler(
    IKatalogSpeicher katalog,
    IRollenSpeicher rollen,
    IBerechtigungen berechtigungen,
    IMandantKontext mandant,
    KontoDienste dienste,
    IPasswortHasher hasher) : IHandler<PasswortZuruecksetzenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(PasswortZuruecksetzenBefehl anfrage, CancellationToken ct)
    {
        var ziel = await Mitglied.ZielPruefenAsync(katalog, rollen, berechtigungen, mandant, anfrage.Akteur, anfrage.KontoId, nurAktiv: true, ct);
        if (!ziel.IstErfolg)
        {
            return ziel.Fehler;
        }

        var konto = ziel.Wert;
        var regeln = await dienste.RegelnAsync(konto.Id, ct);
        var regelnOk = regeln.Pruefen(anfrage.Daten.Passwort, konto.Anmeldename);
        if (!regelnOk.IstErfolg)
        {
            return regelnOk.Fehler;
        }

        konto.PasswortSetzen(hasher.Hashen(anfrage.Daten.Passwort), wechselNoetig: true, dienste.Jetzt);
        await dienste.AlleSitzungenBeendenAsync(konto.Id, ct);
        await katalog.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

/// <summary>Zwei-Faktor-Anmeldung einer Person ausschalten, z. B. bei verlorenem Telefon (KO-14).</summary>
public sealed record ZweiFaktorZuruecksetzenBefehl(KontoId Akteur, KontoId KontoId);

public sealed class ZweiFaktorZuruecksetzenHandler(
    IKatalogSpeicher katalog,
    IRollenSpeicher rollen,
    IBerechtigungen berechtigungen,
    IMandantKontext mandant) : IHandler<ZweiFaktorZuruecksetzenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(ZweiFaktorZuruecksetzenBefehl anfrage, CancellationToken ct)
    {
        var ziel = await Mitglied.ZielPruefenAsync(katalog, rollen, berechtigungen, mandant, anfrage.Akteur, anfrage.KontoId, nurAktiv: true, ct);
        if (!ziel.IstErfolg)
        {
            return ziel.Fehler;
        }

        ziel.Wert.ZweiFaktorAusschalten();
        await katalog.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

internal static class Mitglied
{
    /// <summary>Ob das Konto die letzte aktive Person mit der Rolle Systemadministrator ist (BE-03).</summary>
    public static async Task<bool> LetzterAdminAsync(IKatalogSpeicher katalog, IRollenSpeicher rollen, IMandantKontext mandant, KontoId kontoId, CancellationToken ct)
    {
        var admin = (await rollen.RollenAsync(ct)).FirstOrDefault(r => r.IstSystemadministrator);
        if (admin is null)
        {
            return false;
        }

        var zuweisungen = await rollen.ZuweisungenAsync(ct);
        if (!zuweisungen.Any(z => z.RolleId == admin.Id && z.KontoId == kontoId))
        {
            return false;
        }

        var aktive = (await katalog.MitgliedschaftenImMandantAsync(mandant.MandantId, ct)).Where(m => m.IstAktiv).Select(m => m.KontoId).ToHashSet();
        return !zuweisungen.Any(z => z.RolleId == admin.Id && z.KontoId != kontoId && aktive.Contains(z.KontoId));
    }

    public static readonly Fehler NichtGefunden = Fehler.NichtGefunden("mitglied.nicht_gefunden", "Diese Person gehört nicht zur Organisation.");

    public static MitgliedDto AlsDto(Konto konto, Mitgliedschaft mitgliedschaft, IEnumerable<Rollenzuweisung> zuweisungen) => new(
        konto.Id.Wert,
        konto.Anmeldename,
        konto.Name,
        konto.Email,
        mitgliedschaft.Status == MitgliedschaftStatus.Eingeladen,
        [.. zuweisungen.Where(z => z.KontoId == konto.Id).Select(z => z.RolleId)],
        konto.PasswortWechselNoetig,
        konto.ZweiFaktorAktiv,
        konto.LetzteAnmeldungAm,
        mitgliedschaft.Status == MitgliedschaftStatus.Deaktiviert,
        konto.Profilbild,
        mitgliedschaft.Telefon);

    /// <summary>Alle Rollen gibt es, der Systemadministrator nur durch einen Systemadministrator, sonst Rechte im eigenen Rahmen.</summary>
    public static Result RollenPruefen(Berechtigung akteur, IReadOnlyList<Guid>? gewuenscht, IReadOnlyList<Benutzerrolle> gefunden)
    {
        if (gewuenscht is not null && gewuenscht.Distinct().Count() != gefunden.Count)
        {
            return RolleEntfernenHandler.NichtGefunden;
        }

        if (gefunden.Any(r => r.IstSystemadministrator) && !akteur.IstSystemadministrator)
        {
            return Fehler.Verboten("rolle.rechte_zu_hoch", "Nur ein Systemadministrator kann diese Rolle vergeben.");
        }

        return BerechtigungenDienst.Umfasst(akteur, gefunden.SelectMany(r => r.WirksameRechte(Rechtekatalog.Schluessel)))
            ? Result.Erfolg()
            : Fehler.Verboten("rolle.rechte_zu_hoch", "Rechte, die man selbst nicht hat, können nicht vergeben werden.");
    }

    /// <summary>
    /// Person der Organisation, die der Akteur bearbeiten darf: keine höheren Rechte als die eigenen (BE-04),
    /// und kein Konto der Plattform-Administration.
    /// </summary>
    public static async Task<Result<Konto>> ZielPruefenAsync(
        IKatalogSpeicher katalog,
        IRollenSpeicher rollen,
        IBerechtigungen berechtigungen,
        IMandantKontext mandant,
        KontoId akteurId,
        KontoId kontoId,
        bool nurAktiv,
        CancellationToken ct)
    {
        var mitgliedschaft = await katalog.MitgliedschaftAsync(kontoId, mandant.MandantId, ct);
        var konto = mitgliedschaft is null ? null : await katalog.KontoAsync(kontoId, ct);
        if (konto is null || (nurAktiv && mitgliedschaft is not { IstAktiv: true }))
        {
            return NichtGefunden;
        }

        if (konto.IstPlattformAdministrator && akteurId != kontoId)
        {
            return Fehler.Verboten("mitglied.geschuetzt", "Konten der Plattform-Administration können hier nicht bearbeitet werden.");
        }

        var akteur = await berechtigungen.ImMandantAsync(akteurId.Wert, ct);
        var zuweisungen = await rollen.ZuweisungenAsync(kontoId, ct);
        var (_, rechte) = BerechtigungenDienst.Wirksam((await rollen.RollenAsync(ct)).Where(r => zuweisungen.Any(z => z.RolleId == r.Id)));
        return BerechtigungenDienst.Umfasst(akteur, rechte)
            ? konto
            : Fehler.Verboten("mitglied.rechte_zu_hoch", "Diese Person hat Rechte, die man selbst nicht hat.");
    }
}

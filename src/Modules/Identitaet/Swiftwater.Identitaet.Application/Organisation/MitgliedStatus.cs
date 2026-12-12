using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>
/// Person deaktivieren oder reaktivieren (BE-06): Deaktivierte haben keinen Zugriff auf die Organisation, ihre
/// Daten bleiben. Ohne weitere aktive Organisation wird das Konto überall abgemeldet.
/// </summary>
public sealed record MitgliedAktivSetzenBefehl(KontoId Akteur, KontoId KontoId, bool Aktiv);

public sealed class MitgliedAktivSetzenHandler(
    IKatalogSpeicher katalog,
    IRollenSpeicher rollen,
    IBerechtigungen berechtigungen,
    IMandantKontext mandant,
    KontoDienste dienste,
    IEnumerable<IPersonDeaktiviert> module,
    IApplikationslog log) : IHandler<MitgliedAktivSetzenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(MitgliedAktivSetzenBefehl anfrage, CancellationToken ct)
    {
        if (anfrage.Akteur == anfrage.KontoId)
        {
            return Fehler.Validierung("mitglied.nicht_selbst", "Das eigene Konto lässt sich hier nicht deaktivieren oder löschen.");
        }

        var ziel = await Mitglied.ZielPruefenAsync(katalog, rollen, berechtigungen, mandant, anfrage.Akteur, anfrage.KontoId, nurAktiv: false, ct);
        if (!ziel.IstErfolg)
        {
            return ziel.Fehler;
        }

        var mitgliedschaft = (await katalog.MitgliedschaftAsync(anfrage.KontoId, mandant.MandantId, ct))!;
        if (anfrage.Aktiv)
        {
            mitgliedschaft.Reaktivieren();
        }
        else
        {
            if (await Mitglied.LetzterAdminAsync(katalog, rollen, mandant, anfrage.KontoId, ct))
            {
                return Fehler.Validierung("rolle.letzter_systemadministrator", "Mindestens eine aktive Person muss Systemadministrator bleiben.");
            }

            mitgliedschaft.Deaktivieren(dienste.Jetzt);
            var andere = (await katalog.MitgliedschaftenAsync(anfrage.KontoId, ct)).Any(m => m.IstAktiv && m.MandantId != mandant.MandantId);
            if (!andere && !ziel.Wert.IstPlattformAdministrator)
            {
                await dienste.AlleSitzungenBeendenAsync(anfrage.KontoId, ct);
            }
        }

        await katalog.SpeichernAsync(ct);
        if (!anfrage.Aktiv)
        {
            foreach (var modul in module)
            {
                await modul.DeaktiviertAsync(anfrage.KontoId.Wert, ct);
            }
        }

        await log.SchreibenAsync(Logstufe.Info, "benutzer", $"Person «{ziel.Wert.Anmeldename}» {(anfrage.Aktiv ? "reaktiviert" : "deaktiviert")}", anfrage.Akteur.Wert, ct);
        return Erledigt.Wert;
    }
}

/// <summary>
/// Person löschen (BE-07, BE-13): Einladungen und Konten ohne Anmeldung jederzeit, alle übrigen nur mit dem
/// Recht «Endgültig löschen». Gehört das Konto danach zu keiner Organisation mehr, wird es ganz gelöscht.
/// </summary>
public sealed record MitgliedEntfernenBefehl(KontoId Akteur, KontoId KontoId);

public sealed class MitgliedEntfernenHandler(
    IKatalogSpeicher katalog,
    IRollenSpeicher rollen,
    IBerechtigungen berechtigungen,
    IMandantKontext mandant,
    IEnumerable<IPersonEntfernt> module,
    IEnumerable<IPersonVerwendet> verwendungen,
    IApplikationslog log) : IHandler<MitgliedEntfernenBefehl, MitgliedEntferntDto>
{
    public async Task<Result<MitgliedEntferntDto>> Handle(MitgliedEntfernenBefehl anfrage, CancellationToken ct)
    {
        if (anfrage.Akteur == anfrage.KontoId)
        {
            return Fehler.Validierung("mitglied.nicht_selbst", "Das eigene Konto lässt sich hier nicht deaktivieren oder löschen.");
        }

        var ziel = await Mitglied.ZielPruefenAsync(katalog, rollen, berechtigungen, mandant, anfrage.Akteur, anfrage.KontoId, nurAktiv: false, ct);
        if (!ziel.IstErfolg)
        {
            return ziel.Fehler;
        }

        var konto = ziel.Wert;
        var mitgliedschaft = (await katalog.MitgliedschaftAsync(anfrage.KontoId, mandant.MandantId, ct))!;
        var endgueltig = (await berechtigungen.ImMandantAsync(anfrage.Akteur.Wert, ct)).Hat(Rechte.EndgueltigLoeschen);
        var einfach = (mitgliedschaft.Status == MitgliedschaftStatus.Eingeladen || konto.LetzteAnmeldungAm is null)
            && !await KommtVorAsync(anfrage.KontoId.Wert, ct);
        if (!einfach && !endgueltig)
        {
            return Fehler.Verboten("mitglied.nur_deaktivieren", "Personen, die sich schon angemeldet haben oder in Einsatz- oder Übungsdaten vorkommen, werden deaktiviert; löschen nur mit dem Recht «Endgültig löschen».");
        }

        if (await Mitglied.LetzterAdminAsync(katalog, rollen, mandant, anfrage.KontoId, ct))
        {
            return Fehler.Validierung("rolle.letzter_systemadministrator", "Mindestens eine aktive Person muss Systemadministrator bleiben.");
        }

        foreach (var zuweisung in await rollen.ZuweisungenAsync(anfrage.KontoId, ct))
        {
            rollen.Entfernen(zuweisung);
        }

        await rollen.SpeichernAsync(ct);

        katalog.Entfernen(mitgliedschaft);
        var weitere = (await katalog.MitgliedschaftenAsync(anfrage.KontoId, ct)).Any(m => m.MandantId != mandant.MandantId);
        var kontoLoeschen = !weitere && !konto.IstPlattformAdministrator;
        if (kontoLoeschen)
        {
            katalog.Entfernen(konto);
        }

        await katalog.SpeichernAsync(ct);
        foreach (var modul in module)
        {
            await modul.EntferntAsync(anfrage.KontoId.Wert, kontoLoeschen, ct);
        }

        await log.SchreibenAsync(
            einfach ? Logstufe.Info : Logstufe.Warnung,
            "benutzer",
            $"Person «{konto.Anmeldename}» {(einfach ? "gelöscht" : "endgültig gelöscht")}{(kontoLoeschen ? " (Konto entfernt)" : string.Empty)}",
            anfrage.Akteur.Wert,
            ct);
        return new MitgliedEntferntDto(kontoLoeschen);
    }

    private async Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct)
    {
        foreach (var v in verwendungen)
        {
            if (await v.KommtVorAsync(kontoId, ct))
            {
                return true;
            }
        }

        return false;
    }
}

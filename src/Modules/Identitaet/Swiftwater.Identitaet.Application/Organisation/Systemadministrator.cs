using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Identitaet.Domain.Richtlinien;
using Swiftwater.Identitaet.Domain.Rollen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>
/// Setzt eine Person als Systemadministrator der Organisation des Kontexts ein (Plattform-Administration
/// bzw. Start-Konten). Ein bestehendes Konto wird direkt aktives Mitglied.
/// </summary>
public sealed record SystemadministratorEinsetzenBefehl(SystemadministratorAnfrage Daten, bool PasswortWechselNoetig = true);

public sealed class SystemadministratorEinsetzenHandler(
    IKatalogSpeicher katalog,
    IRollenSpeicher rollen,
    IMandantKontext mandant,
    KontoAnlage anlage) : IHandler<SystemadministratorEinsetzenBefehl, MitgliedDto>
{
    public async Task<Result<MitgliedDto>> Handle(SystemadministratorEinsetzenBefehl anfrage, CancellationToken ct)
    {
        var daten = anfrage.Daten;
        var konto = string.IsNullOrWhiteSpace(daten.Anmeldename)
            ? null
            : await katalog.KontoNachAnmeldenameOderEmailAsync(daten.Anmeldename, ct);
        if (konto is null)
        {
            var neu = await anlage.AnlegenAsync(
                daten.Anmeldename, daten.Name, daten.Email, daten.Passwort, Passwortregeln.Standard, ct, anfrage.PasswortWechselNoetig);
            if (!neu.IstErfolg)
            {
                return neu.Fehler;
            }

            konto = neu.Wert;
        }

        var mitgliedschaft = await katalog.MitgliedschaftAsync(konto.Id, mandant.MandantId, ct);
        if (mitgliedschaft is null)
        {
            mitgliedschaft = Mitgliedschaft.Aktiv(konto.Id, mandant.MandantId, anlage.Jetzt);
            katalog.Hinzufuegen(mitgliedschaft);
        }
        else
        {
            mitgliedschaft.Annehmen();
        }

        await katalog.SpeichernAsync(ct);

        var admin = await rollen.SystemadministratorAsync(ct);
        var zuweisungen = await rollen.ZuweisungenAsync(konto.Id, ct);
        if (zuweisungen.All(z => z.RolleId != admin.Id))
        {
            rollen.Hinzufuegen(new Rollenzuweisung(konto.Id, admin.Id));
            await rollen.SpeichernAsync(ct);
        }

        return Mitglied.AlsDto(konto, mitgliedschaft, await rollen.ZuweisungenAsync(konto.Id, ct));
    }
}

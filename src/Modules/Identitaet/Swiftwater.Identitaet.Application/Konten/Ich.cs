using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Application.Gemeinsam;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Konten;

/// <summary>Das angemeldete Konto mit seinen Organisationen (Mandantenwahl).</summary>
public sealed record IchAbfrage(KontoId KontoId);

public sealed class IchAbfrageHandler(IKatalogSpeicher speicher, IMandantKatalog katalog) : IHandler<IchAbfrage, IchDto>
{
    public async Task<Result<IchDto>> Handle(IchAbfrage anfrage, CancellationToken ct)
    {
        var konto = await speicher.KontoAsync(anfrage.KontoId, ct);
        if (konto is null)
        {
            return KontoDienste.KontoFehlt;
        }

        var mitgliedschaften = await speicher.MitgliedschaftenAsync(konto.Id, ct);
        var richtlinien = await speicher.RichtlinienAsync([.. mitgliedschaften.Select(m => m.MandantId)], ct);
        var organisationen = new List<MeineOrganisationDto>();
        foreach (var mitgliedschaft in mitgliedschaften)
        {
            if (await katalog.NachIdAsync(mitgliedschaft.MandantId, ct) is not { Aktiv: true } mandant)
            {
                continue;
            }

            var verlangt = richtlinien.Any(r => r.Id == mitgliedschaft.MandantId && r.ZweiFaktorVerlangt);
            organisationen.Add(new MeineOrganisationDto(
                mandant.Id.Wert,
                mandant.Kennung,
                mandant.Name,
                mitgliedschaft.Status == MitgliedschaftStatus.Eingeladen,
                verlangt && !konto.ZweiFaktorAktiv));
        }

        return new IchDto(
            konto.Id.Wert,
            konto.Anmeldename,
            konto.Name,
            konto.Email,
            konto.PasswortWechselNoetig,
            konto.ZweiFaktorAktiv,
            konto.IstPlattformAdministrator,
            [.. organisationen.OrderBy(o => o.Name, StringComparer.CurrentCulture)],
            konto.Sprache,
            konto.Geschwindigkeit,
            konto.Profilbild);
    }
}

/// <summary>Einladung einer Organisation annehmen oder ablehnen.</summary>
public sealed record EinladungBeantwortenBefehl(KontoId KontoId, string Kennung, bool Annehmen);

public sealed class EinladungBeantwortenHandler(IKatalogSpeicher speicher, IMandantKatalog katalog)
    : IHandler<EinladungBeantwortenBefehl, Erledigt>
{
    public async Task<Result<Erledigt>> Handle(EinladungBeantwortenBefehl anfrage, CancellationToken ct)
    {
        var mandant = await katalog.NachKennungAsync(anfrage.Kennung, ct);
        var mitgliedschaft = mandant is null ? null : await speicher.MitgliedschaftAsync(anfrage.KontoId, mandant.Id, ct);
        if (mitgliedschaft is not { Status: MitgliedschaftStatus.Eingeladen })
        {
            return Fehler.NichtGefunden("einladung.nicht_gefunden", "Diese Einladung gibt es nicht.");
        }

        if (anfrage.Annehmen)
        {
            mitgliedschaft.Annehmen();
        }
        else
        {
            speicher.Entfernen(mitgliedschaft);
        }

        await speicher.SpeichernAsync(ct);
        return Erledigt.Wert;
    }
}

using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Mitgliedschaften;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>Personen des Mandanten für andere Module.</summary>
public sealed class MitgliederVerzeichnis(IKatalogSpeicher katalog, IMandantKontext mandant) : IMitgliederVerzeichnis
{
    private IReadOnlyList<MitgliedKurz>? _cache;

    public async Task<IReadOnlyList<MitgliedKurz>> ImMandantAsync(CancellationToken ct)
    {
        if (_cache is not null)
        {
            return _cache;
        }

        var mitgliedschaften = await katalog.MitgliedschaftenImMandantAsync(mandant.MandantId, ct);
        var konten = await katalog.KontenAsync([.. mitgliedschaften.Select(m => m.KontoId)], ct);
        _cache =
        [
            .. konten
                .OrderBy(k => k.Name, StringComparer.CurrentCulture)
                .Select(k => new MitgliedKurz(
                    k.Id.Wert,
                    k.Name,
                    k.Anmeldename,
                    mitgliedschaften.First(m => m.KontoId == k.Id).Status switch
                    {
                        MitgliedschaftStatus.Eingeladen => MitgliedStatus.Eingeladen,
                        MitgliedschaftStatus.Deaktiviert => MitgliedStatus.Deaktiviert,
                        _ => MitgliedStatus.Aktiv,
                    })),
        ];
        return _cache;
    }

    public async Task<IReadOnlyList<Guid>> MandantenAsync(Guid kontoId, CancellationToken ct) =>
        [.. (await katalog.MitgliedschaftenAsync(new KontoId(kontoId), ct)).Where(m => m.IstAktiv).Select(m => m.MandantId.Wert)];
}

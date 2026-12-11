using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Sitzungen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>
/// Übersicht «Versionen» (VS-07): Je angemeldetes Gerät der Personen dieser Organisation die gemeldete App-Version,
/// neueste Verwendung zuerst. Browser melden keine Version und erscheinen ohne.
/// </summary>
public sealed record VersionenAbfrage;

public sealed class VersionenAbfrageHandler(IKatalogSpeicher katalog, IMandantKontext mandant, TimeProvider zeit)
    : IHandler<VersionenAbfrage, IReadOnlyList<GeraeteversionDto>>
{
    public async Task<Result<IReadOnlyList<GeraeteversionDto>>> Handle(VersionenAbfrage anfrage, CancellationToken ct)
    {
        var jetzt = zeit.GetUtcNow();
        var mitgliedschaften = await katalog.MitgliedschaftenImMandantAsync(mandant.MandantId, ct);
        var ids = mitgliedschaften.Select(m => m.KontoId).ToList();
        var konten = (await katalog.KontenAsync(ids, ct)).ToDictionary(k => k.Id);
        var sitzungen = await katalog.OffeneSitzungenAsync(ids, ct);
        return Result.Erfolg<IReadOnlyList<GeraeteversionDto>>(
        [
            .. sitzungen
                .Where(s => s.IstGueltig(jetzt) && konten.ContainsKey(s.KontoId))
                .OrderByDescending(s => s.ZuletztVerwendetAm)
                .Select(s => new GeraeteversionDto(
                    konten[s.KontoId].Name,
                    s.Art == Geraeteart.App ? GeraeteartDto.App : GeraeteartDto.Browser,
                    s.Geraet,
                    s.AppVersion,
                    s.ZuletztVerwendetAm)),
        ]);
    }
}

using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Plattform.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Identitaet.Application.Organisation;

/// <summary>Rechte des angemeldeten Kontos in der Organisation der Anfrage (BE-08).</summary>
public sealed record MeineRechteAbfrage(KontoId KontoId);

public sealed class MeineRechteAbfrageHandler(IBerechtigungen berechtigungen, IMandantKatalog katalog, IMandantKontext mandant)
    : IHandler<MeineRechteAbfrage, MeineRechteDto>
{
    public async Task<Result<MeineRechteDto>> Handle(MeineRechteAbfrage anfrage, CancellationToken ct)
    {
        var berechtigung = await berechtigungen.ImMandantAsync(anfrage.KontoId.Wert, ct);
        var eintrag = await katalog.NachIdAsync(mandant.MandantId, ct);
        return new MeineRechteDto(
            eintrag?.Kennung ?? string.Empty,
            eintrag?.Name ?? string.Empty,
            berechtigung.IstSystemadministrator,
            [.. Rechtekatalog.Alle.Select(r => r.Schluessel).Where(berechtigung.Rechte.Contains)]);
    }
}

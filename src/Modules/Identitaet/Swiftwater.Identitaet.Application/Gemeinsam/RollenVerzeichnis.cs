using Swiftwater.Identitaet.Application.Abstraktionen;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Identitaet.Domain.Konten;

namespace Swiftwater.Identitaet.Application.Gemeinsam;

/// <summary>Benutzerrollen des Mandanten für andere Module.</summary>
public sealed class RollenVerzeichnis(IRollenSpeicher speicher) : IRollenVerzeichnis
{
    public async Task<IReadOnlyList<RolleKurz>> ImMandantAsync(CancellationToken ct) =>
        [.. (await speicher.RollenAsync(ct)).Select(r => new RolleKurz(r.Id, r.Name, r.IstSystemadministrator))];

    public async Task<IReadOnlyList<Guid>> RollenVonAsync(Guid kontoId, CancellationToken ct) =>
        [.. (await speicher.ZuweisungenAsync(new KontoId(kontoId), ct)).Select(z => z.RolleId)];
}

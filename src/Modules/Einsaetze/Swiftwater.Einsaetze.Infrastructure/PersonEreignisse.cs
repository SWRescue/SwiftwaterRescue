using Microsoft.EntityFrameworkCore;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Infrastructure.Persistenz.Push;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Infrastructure;

/// <summary>
/// Deaktivieren (BE-06) und Löschen (BE-07) einer Person: Sie tritt aus laufenden Einsätzen aus. Bisherige Einsätze
/// behalten ihre Teilnahmen und Logeinträge; der Name kommt aus dem Konto und fehlt nach dessen Löschen (anonym).
/// Wird das Konto ganz gelöscht, gehen auch seine Push-Geräte.
/// </summary>
internal sealed class PersonEreignisse(IEinsatzVerzeichnis einsaetze, PushDbContext push) : IPersonDeaktiviert, IPersonEntfernt, IPersonVerwendet
{
    public Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct) => einsaetze.KommtVorAsync(kontoId, ct);

    public Task DeaktiviertAsync(Guid kontoId, CancellationToken ct) => einsaetze.AustragenAsync(kontoId, ct);

    public async Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct)
    {
        await einsaetze.AustragenAsync(kontoId, ct);
        if (kontoGeloescht)
        {
            await push.Geraete.Where(g => g.KontoId == kontoId).ExecuteDeleteAsync(ct);
        }
    }
}

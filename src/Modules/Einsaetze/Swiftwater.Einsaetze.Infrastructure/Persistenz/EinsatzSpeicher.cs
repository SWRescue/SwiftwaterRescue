using Microsoft.EntityFrameworkCore;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz;

internal sealed class EinsatzSpeicher(EinsatzDbContext db) : IEinsatzSpeicher
{
    public Task<Einsatz?> EinsatzAsync(Guid id, CancellationToken ct) => db.Einsaetze.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Einsatz>> EinsaetzeAsync(DateTimeOffset beendetSeit, CancellationToken ct) =>
        await db.Einsaetze.Where(e => e.Beendet == null || e.Beendet >= beendetSeit).ToListAsync(ct);

    public async Task<IReadOnlyList<Teilnahme>> TeilnahmenAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        await db.Teilnahmen.Where(t => einsatzIds.Contains(t.EinsatzId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Teilnahme>> AktiveTeilnahmenAsync(Guid kontoId, CancellationToken ct) =>
        await db.Teilnahmen.Where(t => t.KontoId == kontoId && t.Ausgetreten == null
            && db.Einsaetze.Any(e => e.Id == t.EinsatzId && e.Beendet == null)).ToListAsync(ct);

    public async Task<IReadOnlyList<Nachricht>> NachrichtenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Nachrichten.Where(n => n.EinsatzId == einsatzId).ToListAsync(ct);

    public Task<Lesestand?> LesestandAsync(Guid einsatzId, Guid kontoId, CancellationToken ct) =>
        db.Lesestaende.FirstOrDefaultAsync(l => l.EinsatzId == einsatzId && l.KontoId == kontoId, ct);

    public async Task<IReadOnlyList<Rettling>> RettlingeAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Rettlinge.Where(r => r.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task<IReadOnlyList<Externe>> ExterneAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Externe.Where(x => x.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task<IReadOnlyList<Logeintrag>> LogAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Log.Where(l => l.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct) =>
        await db.Teilnahmen.AnyAsync(t => t.KontoId == kontoId, ct)
        || await db.Einsaetze.AnyAsync(e => e.GestartetVon == kontoId || e.BeendetVon == kontoId, ct)
        || await db.Nachrichten.AnyAsync(n => n.KontoId == kontoId, ct)
        || await db.Log.AnyAsync(l => l.KontoId == kontoId, ct);

    public void Hinzufuegen(Einsatz einsatz) => db.Einsaetze.Add(einsatz);

    public void Hinzufuegen(Teilnahme teilnahme) => db.Teilnahmen.Add(teilnahme);

    public void Hinzufuegen(Nachricht nachricht) => db.Nachrichten.Add(nachricht);

    public void Hinzufuegen(Lesestand lesestand) => db.Lesestaende.Add(lesestand);

    public void Hinzufuegen(Rettling rettling) => db.Rettlinge.Add(rettling);

    public void Hinzufuegen(Externe externe) => db.Externe.Add(externe);

    public void Hinzufuegen(Logeintrag eintrag) => db.Log.Add(eintrag);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

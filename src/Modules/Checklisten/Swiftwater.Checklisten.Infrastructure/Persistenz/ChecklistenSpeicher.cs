using Microsoft.EntityFrameworkCore;
using Swiftwater.Checklisten.Application;
using Swiftwater.Checklisten.Domain;

namespace Swiftwater.Checklisten.Infrastructure.Persistenz;

internal sealed class ChecklistenSpeicher(ChecklistenDbContext db) : IChecklistenSpeicher
{
    public async Task<IReadOnlyList<Checkliste>> ChecklistenAsync(CancellationToken ct)
    {
        await db.Checklisten.LoadAsync(ct);
        return [.. db.Checklisten.Local];
    }

    public async Task<Checkliste?> ChecklisteAsync(Guid id, CancellationToken ct) =>
        db.Checklisten.Local.FirstOrDefault(x => x.Id == id) ?? await db.Checklisten.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyDictionary<Guid, int>> AusgefuelltAsync(CancellationToken ct) =>
        await db.Laeufe.GroupBy(x => x.ChecklisteId).Select(g => new { g.Key, Anzahl = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Anzahl, ct);

    public async Task<IReadOnlyList<Checklistenlauf>> LaeufeAsync(Guid kontoId, IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct)
    {
        var ids = einsatzIds.ToList();
        await db.Laeufe.Where(x => x.KontoId == kontoId && ids.Contains(x.EinsatzId)).LoadAsync(ct);
        return [.. db.Laeufe.Local.Where(x => x.KontoId == kontoId && ids.Contains(x.EinsatzId))];
    }

    public async Task<IReadOnlyList<Checklistenlauf>> EinsatzlaeufeAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Laeufe.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Laeufe.Local.Where(x => x.EinsatzId == einsatzId)];
    }

    public async Task<IReadOnlyList<Checklistenlauf>> KontrollenAsync(CancellationToken ct)
    {
        await db.Laeufe.Where(x => x.EinsatzId == Guid.Empty).LoadAsync(ct);
        return [.. db.Laeufe.Local.Where(x => x.EinsatzId == Guid.Empty)];
    }

    public async Task<Checklistenlauf?> LaufAsync(Guid id, CancellationToken ct) =>
        db.Laeufe.Local.FirstOrDefault(x => x.Id == id) ?? await db.Laeufe.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<Mangel>> MaengelAsync(IReadOnlyCollection<Guid> laufIds, CancellationToken ct)
    {
        if (laufIds.Count == 0)
        {
            return [];
        }

        var ids = laufIds.ToList();
        await db.Maengel.Where(x => ids.Contains(x.LaufId)).LoadAsync(ct);
        return [.. db.Maengel.Local.Where(x => ids.Contains(x.LaufId))];
    }

    public async Task<Mangel?> MangelAsync(Guid id, CancellationToken ct) =>
        db.Maengel.Local.FirstOrDefault(x => x.Id == id) ?? await db.Maengel.FirstOrDefaultAsync(x => x.Id == id, ct);

    public void Hinzufuegen<T>(T eintrag)
        where T : class => db.Add(eintrag);

    public void Entfernen<T>(T eintrag)
        where T : class => db.Remove(eintrag);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

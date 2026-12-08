using Microsoft.EntityFrameworkCore;
using Swiftwater.Planungen.Application;
using Swiftwater.Planungen.Domain;

namespace Swiftwater.Planungen.Infrastructure.Persistenz;

internal sealed class PlanungenSpeicher(PlanungenDbContext db) : IPlanungenSpeicher
{
    public async Task<IReadOnlyList<Planung>> PlanungenAsync(CancellationToken ct)
    {
        await db.Planungen.LoadAsync(ct);
        return [.. db.Planungen.Local];
    }

    public async Task<Planung?> PlanungAsync(Guid id, CancellationToken ct) =>
        db.Planungen.Local.FirstOrDefault(x => x.Id == id) ?? await db.Planungen.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task<IReadOnlyList<Anmeldung>> AnmeldungenAsync(IReadOnlyCollection<Guid> planungIds, CancellationToken ct)
    {
        if (planungIds.Count == 0)
        {
            return [];
        }

        var ids = planungIds.ToList();
        await db.Anmeldungen.Where(x => ids.Contains(x.PlanungId)).LoadAsync(ct);
        return [.. db.Anmeldungen.Local.Where(x => ids.Contains(x.PlanungId) && db.Entry(x).State != EntityState.Deleted)];
    }

    public async Task<IReadOnlyList<Anmeldung>> AnmeldungenVonAsync(Guid kontoId, CancellationToken ct)
    {
        await db.Anmeldungen.Where(x => x.KontoId == kontoId).LoadAsync(ct);
        return [.. db.Anmeldungen.Local.Where(x => x.KontoId == kontoId)];
    }

    public async Task<Planung?> PlanungZuEinsatzAsync(Guid einsatzId, CancellationToken ct) =>
        db.Planungen.Local.FirstOrDefault(x => x.EinsatzId == einsatzId) ?? await db.Planungen.FirstOrDefaultAsync(x => x.EinsatzId == einsatzId, ct);

    public async Task<IReadOnlyList<Uebungselement>> ElementeAsync(IReadOnlyCollection<Guid> planungIds, CancellationToken ct)
    {
        if (planungIds.Count == 0)
        {
            return [];
        }

        var ids = planungIds.ToList();
        await db.Elemente.Where(x => ids.Contains(x.PlanungId)).LoadAsync(ct);
        return [.. db.Elemente.Local.Where(x => ids.Contains(x.PlanungId) && db.Entry(x).State != EntityState.Deleted).OrderBy(x => x.Reihenfolge)];
    }

    public async Task<bool> FreigabeSpeichernAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException fehler)
        {
            foreach (var eintrag in fehler.Entries)
            {
                await eintrag.ReloadAsync(ct);
            }

            return false;
        }
    }

    public void Hinzufuegen<T>(T eintrag)
        where T : class => db.Add(eintrag);

    public void Entfernen<T>(T eintrag)
        where T : class => db.Remove(eintrag);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

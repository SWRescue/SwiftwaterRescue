using Microsoft.EntityFrameworkCore;
using Swiftwater.Konzepte.Application;
using Swiftwater.Konzepte.Domain;

namespace Swiftwater.Konzepte.Infrastructure.Persistenz;

internal sealed class KonzepteSpeicher(KonzepteDbContext db) : IKonzepteSpeicher
{
    public async Task<IReadOnlyList<Konzept>> KonzepteAsync(CancellationToken ct)
    {
        await db.Konzepte.LoadAsync(ct);
        return [.. db.Konzepte.Local.Where(x => db.Entry(x).State != EntityState.Deleted)];
    }

    public async Task<IReadOnlyList<Konzeptladung>> LadungenAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Ladungen.Where(x => x.EinsatzId == einsatzId).LoadAsync(ct);
        return [.. db.Ladungen.Local.Where(x => x.EinsatzId == einsatzId && db.Entry(x).State != EntityState.Deleted)];
    }

    public async Task<IReadOnlyList<Konzeptladung>> AlleLadungenAsync(CancellationToken ct)
    {
        await db.Ladungen.LoadAsync(ct);
        return [.. db.Ladungen.Local.Where(x => db.Entry(x).State != EntityState.Deleted)];
    }

    public async Task<IReadOnlyList<Typverhalten>> TypverhaltenAsync(CancellationToken ct)
    {
        await db.Typverhalten.LoadAsync(ct);
        return [.. db.Typverhalten.Local];
    }

    public async Task<bool> VersuchenAsync(CancellationToken ct)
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
        catch (DbUpdateException fehler)
        {
            // Eindeutiger Index: eine andere Anfrage hat die Ladung gleichzeitig angelegt.
            foreach (var eintrag in fehler.Entries.Where(e => e.State == EntityState.Added))
            {
                eintrag.State = EntityState.Detached;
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

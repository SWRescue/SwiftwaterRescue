using Microsoft.EntityFrameworkCore;
using Swiftwater.Sicherheit.Application;
using Swiftwater.Sicherheit.Domain;

namespace Swiftwater.Sicherheit.Infrastructure.Persistenz;

internal sealed class SicherheitSpeicher(SicherheitDbContext db) : ISicherheitsSpeicher
{
    public async Task<Sicherheitseinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        var e = db.Einstellungen.Local.FirstOrDefault() ?? await db.Einstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Sicherheitseinstellungen.Neu();
            db.Einstellungen.Add(e);
        }

        return e;
    }

    public async Task<Einsatzsicherheit> EinsatzAsync(Guid einsatzId, CancellationToken ct)
    {
        var e = db.Einsaetze.Local.FirstOrDefault(x => x.Id == einsatzId) ?? await db.Einsaetze.FirstOrDefaultAsync(x => x.Id == einsatzId, ct);
        if (e is null)
        {
            e = Einsatzsicherheit.Neu(einsatzId);
            db.Einsaetze.Add(e);
        }

        return e;
    }

    public async Task<IReadOnlyList<Notruf>> NotrufeAsync(Guid einsatzId, bool nurLaufende, CancellationToken ct) =>
        Mit(await db.Notrufe.Where(n => n.EinsatzId == einsatzId && (!nurLaufende || n.Beendet == null)).OrderBy(n => n.Ausgeloest).ToListAsync(ct),
            db.Notrufe.Local.Where(n => n.EinsatzId == einsatzId && (!nurLaufende || n.Laeuft)));

    public async Task<IReadOnlyList<Wasserzeit>> WasserzeitenAsync(Guid einsatzId, bool nurLaufende, CancellationToken ct) =>
        Mit(await db.Wasserzeiten.Where(w => w.EinsatzId == einsatzId && (!nurLaufende || w.Ende == null)).OrderBy(w => w.Start).ToListAsync(ct),
            db.Wasserzeiten.Local.Where(w => w.EinsatzId == einsatzId && (!nurLaufende || w.Laeuft)));

    public async Task<IReadOnlyList<Wasserzeit>> WasserzeitenAsync(IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct) =>
        await db.Wasserzeiten.AsNoTracking()
            .Where(w => einsatzIds.Contains(w.EinsatzId) && w.Ende != null && (kontoId == null || w.KontoId == kontoId))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<Totmannmeldung>> TotmannAsync(Guid einsatzId, bool nurOffene, CancellationToken ct) =>
        Mit(await db.Totmann.Where(t => t.EinsatzId == einsatzId && (!nurOffene || t.Ende == null)).OrderBy(t => t.Beginn).ToListAsync(ct),
            db.Totmann.Local.Where(t => t.EinsatzId == einsatzId && (!nurOffene || t.Offen)));

    public async Task<IReadOnlyList<Einsatzkraftzustand>> ZustaendeAsync(Guid einsatzId, CancellationToken ct) =>
        Mit(await db.Zustaende.Where(z => z.EinsatzId == einsatzId).ToListAsync(ct), db.Zustaende.Local.Where(z => z.EinsatzId == einsatzId));

    public async Task<Einsatzkraftzustand> ZustandAsync(Guid einsatzId, Guid kontoId, CancellationToken ct)
    {
        var z = db.Zustaende.Local.FirstOrDefault(x => x.EinsatzId == einsatzId && x.KontoId == kontoId)
            ?? await db.Zustaende.FirstOrDefaultAsync(x => x.EinsatzId == einsatzId && x.KontoId == kontoId, ct);
        if (z is null)
        {
            z = Einsatzkraftzustand.Neu(einsatzId, kontoId);
            db.Zustaende.Add(z);
        }

        return z;
    }

    public async Task<Kaelteschutzvorgabe?> KaelteschutzAsync(Guid kontoId, CancellationToken ct) =>
        db.Kaelteschutz.Local.FirstOrDefault(x => x.KontoId == kontoId) ?? await db.Kaelteschutz.FirstOrDefaultAsync(x => x.KontoId == kontoId, ct);

    public void Hinzufuegen(Notruf notruf) => db.Notrufe.Add(notruf);

    public void Hinzufuegen(Wasserzeit wasserzeit) => db.Wasserzeiten.Add(wasserzeit);

    public void Hinzufuegen(Totmannmeldung meldung) => db.Totmann.Add(meldung);

    public void Hinzufuegen(Kaelteschutzvorgabe vorgabe) => db.Kaelteschutz.Add(vorgabe);

    public async Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct)
    {
        await db.Notrufe.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Wasserzeiten.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Totmann.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Zustaende.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Kaelteschutz.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
    }

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);

    /// <summary>Geladene Zeilen und noch nicht gespeicherte neue derselben Abfrage.</summary>
    private static List<T> Mit<T>(List<T> geladen, IEnumerable<T> lokal)
        where T : class
    {
        foreach (var x in lokal)
        {
            if (!geladen.Contains(x))
            {
                geladen.Add(x);
            }
        }

        return geladen;
    }
}

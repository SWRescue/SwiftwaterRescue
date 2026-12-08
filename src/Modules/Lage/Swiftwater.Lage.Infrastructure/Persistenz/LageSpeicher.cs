using Microsoft.EntityFrameworkCore;
using Swiftwater.Lage.Application;
using Swiftwater.Lage.Domain;

namespace Swiftwater.Lage.Infrastructure.Persistenz;

internal sealed class LageSpeicher(LageDbContext db) : ILageSpeicher
{
    public Task<Einsatzlage?> LageAsync(Guid einsatzId, CancellationToken ct) => db.Lagen.FirstOrDefaultAsync(l => l.Id == einsatzId, ct);

    public async Task<IReadOnlyList<Markierung>> MarkierungenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Markierungen.Where(m => m.EinsatzId == einsatzId && m.Entfernt == null).OrderBy(m => m.Erstellt).ToListAsync(ct);

    public async Task<IReadOnlyList<Markierung>> AlleMarkierungenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Markierungen.AsNoTracking().Where(m => m.EinsatzId == einsatzId).OrderBy(m => m.Erstellt).ToListAsync(ct);

    public Task<Markierung?> MarkierungAsync(Guid einsatzId, Guid id, CancellationToken ct) =>
        db.Markierungen.FirstOrDefaultAsync(m => m.EinsatzId == einsatzId && m.Id == id, ct);

    public async Task<(int Anzahl, DateTimeOffset? Letzte)> AbsuchestandAsync(Guid einsatzId, CancellationToken ct)
    {
        var abfrage = db.Absuche.Where(a => a.EinsatzId == einsatzId);
        var anzahl = await abfrage.CountAsync(ct);
        var letzte = anzahl == 0 ? null : await abfrage.MaxAsync(a => (DateTimeOffset?)a.Zeit, ct);
        return (anzahl, letzte);
    }

    public async Task<IReadOnlyList<Absuche>> AbsucheAsync(Guid einsatzId, DateTimeOffset seit, CancellationToken ct) =>
        await db.Absuche.AsNoTracking().Where(a => a.EinsatzId == einsatzId && a.Zeit > seit).OrderBy(a => a.Zeit).ToListAsync(ct);

    public async Task<IReadOnlyList<Absuche>> AbsucheAsync(Guid einsatzId, Absucheart art, IReadOnlyCollection<string> schluessel, CancellationToken ct)
    {
        var ergebnis = new List<Absuche>();
        foreach (var teil in schluessel.Chunk(500))
        {
            ergebnis.AddRange(await db.Absuche.Where(a => a.EinsatzId == einsatzId && a.Art == art && teil.Contains(a.Schluessel)).ToListAsync(ct));
        }

        return ergebnis;
    }

    public async Task<Lageeinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        var e = db.Einstellungen.Local.FirstOrDefault() ?? await db.Einstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Lageeinstellungen.Neu();
            db.Einstellungen.Add(e);
        }

        return e;
    }

    public async Task<IReadOnlyList<Standortkategorie>> KategorienAsync(CancellationToken ct) => await db.Kategorien.ToListAsync(ct);

    public async Task<IReadOnlyList<Standorteigenschaft>> EigenschaftenAsync(CancellationToken ct) => await db.Eigenschaften.ToListAsync(ct);

    public async Task<IReadOnlyList<FesterStandort>> StandorteAsync(CancellationToken ct) => await db.Standorte.ToListAsync(ct);

    public Task<FesterStandort?> StandortAsync(Guid id, CancellationToken ct) => db.Standorte.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<FesterStandort>> ZumAbgleichAsync(int max, DateTimeOffset geprueftVor, CancellationToken ct) =>
        await db.Standorte
            .Where(s => s.QuelleStatus != null && (s.QuelleGeprueft == null || s.QuelleGeprueft < geprueftVor))
            .OrderBy(s => s.QuelleGeprueft)
            .Take(max)
            .ToListAsync(ct);

    public void Hinzufuegen(Einsatzlage lage) => db.Lagen.Add(lage);

    public void Hinzufuegen(Markierung markierung) => db.Markierungen.Add(markierung);

    public void Hinzufuegen(Absuche absuche) => db.Absuche.Add(absuche);

    public void Hinzufuegen(Standortkategorie kategorie) => db.Kategorien.Add(kategorie);

    public void Hinzufuegen(Standorteigenschaft eigenschaft) => db.Eigenschaften.Add(eigenschaft);

    public void Hinzufuegen(FesterStandort standort) => db.Standorte.Add(standort);

    public void Entfernen(Standortkategorie kategorie) => db.Kategorien.Remove(kategorie);

    public void Entfernen(Standorteigenschaft eigenschaft) => db.Eigenschaften.Remove(eigenschaft);

    public void Entfernen(FesterStandort standort) => db.Standorte.Remove(standort);

    public async Task AnonymisierenAsync(Guid kontoId, CancellationToken ct)
    {
        await db.Markierungen.Where(m => m.ErstelltVon == kontoId).ExecuteUpdateAsync(s => s.SetProperty(m => m.ErstelltVon, (Guid?)null), ct);
        await db.Absuche.Where(a => a.KontoId == kontoId).ExecuteUpdateAsync(s => s.SetProperty(a => a.KontoId, (Guid?)null), ct);
    }

    public async Task<bool> SpeichernAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            // Eindeutiger Schlüssel verletzt oder gleichzeitig geändert: Die Änderung verwerfen, der Aufrufer meldet einen Konflikt.
            db.ChangeTracker.Clear();
            return false;
        }
    }
}

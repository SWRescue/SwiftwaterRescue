using Microsoft.EntityFrameworkCore;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Domain;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

internal sealed class FahrzeugSpeicher(MittelDbContext db) : IFahrzeugSpeicher
{
    public async Task<Fahrzeugeinstellungen> FahrzeugeinstellungenAsync(CancellationToken ct)
    {
        var e = db.Fahrzeugeinstellungen.Local.FirstOrDefault() ?? await db.Fahrzeugeinstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is not null)
        {
            return e;
        }

        // FZ-02: beim ersten Zugriff die drei Standardarten anlegen
        e = Fahrzeugeinstellungen.Neu();
        db.Fahrzeugeinstellungen.Add(e);
        if (!await db.Fahrzeugarten.AnyAsync(ct))
        {
            foreach (var art in Standardarten.Erstellen())
            {
                db.Fahrzeugarten.Add(art);
            }
        }

        // Sofort speichern: Standard-UUID und Arten müssen auch nach einer reinen Abfrage gleich bleiben
        await db.SaveChangesAsync(ct);
        return e;
    }

    public async Task<IReadOnlyList<Fahrzeugart>> ArtenAsync(CancellationToken ct)
    {
        await FahrzeugeinstellungenAsync(ct);
        var gespeichert = await db.Fahrzeugarten.ToListAsync(ct);
        return [.. gespeichert.Union(db.Fahrzeugarten.Local.Where(a => db.Entry(a).State == EntityState.Added))];
    }

    public async Task<IReadOnlyList<Fahrzeug>> FahrzeugeAsync(bool geloeschte, CancellationToken ct)
    {
        var gespeichert = await db.Fahrzeuge.Where(f => geloeschte || !f.Geloescht).ToListAsync(ct);
        return [.. gespeichert.Union(db.Fahrzeuge.Local.Where(f => db.Entry(f).State == EntityState.Added && (geloeschte || !f.Geloescht)))];
    }

    public async Task<IReadOnlyList<Mangel>> MaengelAsync(DateTimeOffset behobenSeit, CancellationToken ct) =>
        await db.Maengel.Where(m => m.Behoben == null || m.Behoben >= behobenSeit).ToListAsync(ct);

    public async Task<Mangel?> MangelAsync(Guid id, CancellationToken ct) => await db.Maengel.FirstOrDefaultAsync(m => m.Id == id, ct);

    public Task<bool> ArtBenutztAsync(Guid artId, CancellationToken ct) => db.Fahrzeuge.AnyAsync(f => f.ArtId == artId, ct);

    public Task<bool> GesichtetAsync(Guid einsatzId, Guid fahrzeugId, CancellationToken ct) =>
        db.Fahrzeugsichtungen.AnyAsync(s => s.EinsatzId == einsatzId && s.FahrzeugId == fahrzeugId, ct);

    public async Task<DateTimeOffset?> LetzteSichtungAsync(Guid einsatzId, Guid fahrzeugId, CancellationToken ct) =>
        await db.Fahrzeugsichtungen.Where(s => s.EinsatzId == einsatzId && s.FahrzeugId == fahrzeugId).MaxAsync(s => (DateTimeOffset?)s.Zeit, ct);

    public async Task<IReadOnlyList<Insasse>> InsassenAsync(Guid einsatzId, CancellationToken ct)
    {
        var gespeichert = await db.Insassen.Where(i => i.EinsatzId == einsatzId).ToListAsync(ct);
        return [.. gespeichert.Union(db.Insassen.Local.Where(i => i.EinsatzId == einsatzId && db.Entry(i).State == EntityState.Added))
            .Where(i => db.Entry(i).State != EntityState.Deleted)];
    }

    public void Hinzufuegen(Fahrzeugart art) => db.Fahrzeugarten.Add(art);

    public void Hinzufuegen(Fahrzeug fahrzeug) => db.Fahrzeuge.Add(fahrzeug);

    public void Hinzufuegen(Mangel mangel) => db.Maengel.Add(mangel);

    public void Hinzufuegen(Fahrzeugsichtung sichtung) => db.Fahrzeugsichtungen.Add(sichtung);

    public void Hinzufuegen(Insasse insasse) => db.Insassen.Add(insasse);

    public void Entfernen(Fahrzeugart art) => db.Fahrzeugarten.Remove(art);

    public void Entfernen(Fahrzeug fahrzeug) => db.Fahrzeuge.Remove(fahrzeug);

    public void Entfernen(Mangel mangel) => db.Maengel.Remove(mangel);

    public void Entfernen(Insasse insasse) => db.Insassen.Remove(insasse);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

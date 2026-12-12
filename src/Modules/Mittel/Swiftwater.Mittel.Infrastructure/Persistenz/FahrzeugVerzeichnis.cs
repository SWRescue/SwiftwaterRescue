using Microsoft.EntityFrameworkCore;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Mittel.Domain;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

internal sealed class FahrzeugVerzeichnis(MittelDbContext db, TimeProvider zeit) : IFahrzeugVerzeichnis
{
    public async Task<IReadOnlyList<FahrzeugEintrag>> FahrzeugeAsync(CancellationToken ct) =>
        await db.Fahrzeuge.AsNoTracking()
            .Where(f => !f.Geloescht)
            .OrderBy(f => f.Reihenfolge)
            .Select(f => new FahrzeugEintrag(f.Id, f.Name, f.ArtId, f.Kuerzel, f.Reihenfolge))
            .ToListAsync(ct);

    public async Task<Guid?> FahrzeugImEinsatzAsync(Guid einsatzId, Guid kontoId, CancellationToken ct) =>
        await db.Insassen.AsNoTracking()
            .Where(i => i.EinsatzId == einsatzId && i.KontoId == kontoId)
            .Select(i => (Guid?)i.FahrzeugId)
            .FirstOrDefaultAsync(ct);

    public async Task<Guid?> MangelMeldenAsync(Guid fahrzeugId, string text, bool einsatzrelevant, Guid von, CancellationToken ct)
    {
        if (!await db.Fahrzeuge.AnyAsync(f => f.Id == fahrzeugId && !f.Geloescht, ct))
        {
            return null;
        }

        var m = Mangel.Neu(fahrzeugId, text.Length > 500 ? text[..500] : text, einsatzrelevant, von, zeit.GetUtcNow());
        if (!m.IstErfolg)
        {
            return null;
        }

        db.Maengel.Add(m.Wert);
        await db.SaveChangesAsync(ct);
        return m.Wert.Id;
    }

    public Task MangelEntfernenAsync(Guid mangelId, CancellationToken ct) =>
        db.Maengel.Where(m => m.Id == mangelId).ExecuteDeleteAsync(ct);
}

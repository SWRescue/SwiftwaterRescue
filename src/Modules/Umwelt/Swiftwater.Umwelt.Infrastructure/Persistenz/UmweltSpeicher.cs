using Microsoft.EntityFrameworkCore;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Infrastructure.Persistenz;

internal sealed class UmweltSpeicher(UmweltDbContext db) : IUmweltSpeicher
{
    public async Task<Umwelteinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        var e = db.Einstellungen.Local.FirstOrDefault() ?? await db.Einstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Umwelteinstellungen.Neu();
            db.Einstellungen.Add(e);
        }

        return e;
    }

    public async Task<PersoenlicheStationen?> MeineAsync(Guid kontoId, bool erstellen, CancellationToken ct)
    {
        var m = db.Meine.Local.FirstOrDefault(x => x.KontoId == kontoId) ?? await db.Meine.FirstOrDefaultAsync(x => x.KontoId == kontoId, ct);
        if (m is null && erstellen)
        {
            m = PersoenlicheStationen.Neu(kontoId);
            db.Meine.Add(m);
        }

        return m;
    }

    public async Task<IReadOnlyList<Einsatzmessung>> MessungenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Messungen.Where(m => m.EinsatzId == einsatzId).OrderBy(m => m.Zeit).ThenBy(m => m.DistanzM).ToListAsync(ct);

    public void Hinzufuegen(Einsatzmessung messung) => db.Messungen.Add(messung);

    public Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct) => db.Meine.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

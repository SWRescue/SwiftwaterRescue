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

    public async Task<Unwettereinstellungen> UnwettereinstellungenAsync(CancellationToken ct)
    {
        var e = db.Unwettereinstellungen.Local.FirstOrDefault() ?? await db.Unwettereinstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Unwettereinstellungen.Neu();
            db.Unwettereinstellungen.Add(e);
        }

        return e;
    }

    public async Task<IReadOnlyList<Unwettermeldung>> UnwettermeldungenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Unwettermeldungen.Where(m => m.EinsatzId == einsatzId).ToListAsync(ct);

    public void Hinzufuegen(Unwettermeldung meldung) => db.Unwettermeldungen.Add(meldung);

    public async Task<Pegelueberwachung?> PegelueberwachungAsync(Guid einsatzId, CancellationToken ct) =>
        db.Pegelueberwachungen.Local.FirstOrDefault(x => x.EinsatzId == einsatzId)
        ?? await db.Pegelueberwachungen.FirstOrDefaultAsync(x => x.EinsatzId == einsatzId, ct);

    public void Hinzufuegen(Pegelueberwachung ueberwachung) => db.Pegelueberwachungen.Add(ueberwachung);

    public async Task<Kennlinie?> KennlinieAsync(string stationId, CancellationToken ct) =>
        db.Kennlinien.Local.FirstOrDefault(x => x.StationId == stationId)
        ?? await db.Kennlinien.FirstOrDefaultAsync(x => x.StationId == stationId, ct);

    public async Task<IReadOnlyList<Kennlinie>> KennlinienAsync(CancellationToken ct) =>
        await db.Kennlinien.OrderBy(x => x.Gewaesser).ThenBy(x => x.Name).ToListAsync(ct);

    public void Hinzufuegen(Kennlinie kennlinie) => db.Kennlinien.Add(kennlinie);

    public async Task<Fliessueberwachung?> FliessueberwachungAsync(Guid einsatzId, CancellationToken ct) =>
        db.Fliessueberwachungen.Local.FirstOrDefault(x => x.EinsatzId == einsatzId)
        ?? await db.Fliessueberwachungen.FirstOrDefaultAsync(x => x.EinsatzId == einsatzId, ct);

    public void Hinzufuegen(Fliessueberwachung ueberwachung) => db.Fliessueberwachungen.Add(ueberwachung);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

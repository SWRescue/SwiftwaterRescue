using Microsoft.EntityFrameworkCore;
using Swiftwater.Assistent.Application;
using Swiftwater.Assistent.Domain;

namespace Swiftwater.Assistent.Infrastructure.Persistenz;

internal sealed class AssistentSpeicher(AssistentDbContext db) : IAssistentSpeicher
{
    public async Task<Assistenteinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        var e = db.Einstellungen.Local.FirstOrDefault() ?? await db.Einstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Assistenteinstellungen.Neu();
            db.Einstellungen.Add(e);
        }

        return e;
    }

    public async Task<Assistentwahl?> WahlAsync(Guid kontoId, bool erstellen, CancellationToken ct)
    {
        var w = db.Wahlen.Local.FirstOrDefault(x => x.KontoId == kontoId) ?? await db.Wahlen.FirstOrDefaultAsync(x => x.KontoId == kontoId, ct);
        if (w is null && erstellen)
        {
            w = Assistentwahl.Neu(kontoId);
            db.Wahlen.Add(w);
        }

        return w;
    }

    public void Hinzufuegen(Assistentnutzung nutzung) => db.Nutzungen.Add(nutzung);

    public Task<int> AnzahlAsync(DateTimeOffset seit, Guid? kontoId, CancellationToken ct) =>
        db.Nutzungen.CountAsync(n => n.Zeit >= seit && (kontoId == null || n.KontoId == kontoId), ct);

    public async Task<IReadOnlyList<Assistentnutzung>> NutzungenAsync(DateTimeOffset seit, CancellationToken ct) =>
        await db.Nutzungen.AsNoTracking().Where(n => n.Zeit >= seit).ToListAsync(ct);

    public async Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct)
    {
        await db.Wahlen.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
        await db.Nutzungen.Where(x => x.KontoId == kontoId).ExecuteDeleteAsync(ct);
    }

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

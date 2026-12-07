using Microsoft.EntityFrameworkCore;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz.Push;

internal sealed class PushGeraeteSpeicher(PushDbContext db) : IPushGeraeteSpeicher
{
    public Task<PushGeraet?> NachTokenAsync(string token, CancellationToken ct) => db.Geraete.FirstOrDefaultAsync(g => g.Token == token, ct);

    public async Task<IReadOnlyList<PushGeraet>> VonKontenAsync(IReadOnlyCollection<Guid> konten, CancellationToken ct) =>
        await db.Geraete.Where(g => konten.Contains(g.KontoId)).ToListAsync(ct);

    public void Hinzufuegen(PushGeraet geraet) => db.Geraete.Add(geraet);

    public void Entfernen(PushGeraet geraet) => db.Geraete.Remove(geraet);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

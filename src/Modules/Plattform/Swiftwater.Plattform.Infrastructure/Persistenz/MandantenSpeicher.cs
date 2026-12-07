using Microsoft.EntityFrameworkCore;
using Swiftwater.Plattform.Application.Abstraktionen;
using Swiftwater.Plattform.Domain.Mandanten;

namespace Swiftwater.Plattform.Infrastructure.Persistenz;

internal sealed class MandantenSpeicher(PlattformDbContext db) : IMandantenSpeicher
{
    public Task<Mandant?> NachKennungAsync(MandantKennung kennung, CancellationToken ct) =>
        db.Mandanten.SingleOrDefaultAsync(m => m.Kennung == kennung, ct);

    public async Task<IReadOnlyList<Mandant>> AlleAsync(CancellationToken ct) =>
        await db.Mandanten.OrderBy(m => m.Name).ToListAsync(ct);

    public Task<bool> KennungVergebenAsync(MandantKennung kennung, CancellationToken ct) =>
        db.Mandanten.AnyAsync(m => m.Kennung == kennung, ct);

    public void Hinzufuegen(Mandant mandant) => db.Mandanten.Add(mandant);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

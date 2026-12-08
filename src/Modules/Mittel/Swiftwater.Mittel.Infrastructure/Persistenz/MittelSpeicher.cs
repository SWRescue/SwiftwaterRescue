using Microsoft.EntityFrameworkCore;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Domain;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

internal sealed class MittelSpeicher(MittelDbContext db) : IMittelSpeicher
{
    public async Task<Helikoptereinstellungen> EinstellungenAsync(CancellationToken ct)
    {
        var e = db.Helikoptereinstellungen.Local.FirstOrDefault() ?? await db.Helikoptereinstellungen.OrderBy(x => x.Id).FirstOrDefaultAsync(ct);
        if (e is null)
        {
            e = Helikoptereinstellungen.Neu();
            db.Helikoptereinstellungen.Add(e);
        }

        return e;
    }

    public async Task<EinsatzHelikopter?> SchalterAsync(Guid einsatzId, CancellationToken ct) =>
        db.EinsatzHelikopter.Local.FirstOrDefault(x => x.EinsatzId == einsatzId) ?? await db.EinsatzHelikopter.FirstOrDefaultAsync(x => x.EinsatzId == einsatzId, ct);

    public void Hinzufuegen(EinsatzHelikopter schalter) => db.EinsatzHelikopter.Add(schalter);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

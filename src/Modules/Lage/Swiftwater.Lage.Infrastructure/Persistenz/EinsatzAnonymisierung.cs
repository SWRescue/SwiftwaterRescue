using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Infrastructure.Persistenz;

/// <summary>Markierungen und abgesuchte Strecken eines beendeten Einsatzes anonymisieren (LO-07).</summary>
internal sealed class LageAnonymisierung(LageDbContext db) : IEinsatzAnonymisierung
{
    public async Task AnonymisierenAsync(Anonymisierungsauftrag a, CancellationToken ct)
    {
        if (!Anonymisierungshilfe.KontenErsetzen(a.Stufe))
        {
            return;
        }

        var markierungen = db.Markierungen.Where(m => m.EinsatzId == a.EinsatzId);
        await Anonymisierungshilfe.KontenAsync(markierungen, m => m.ErstelltVon, a.Pseudonym, ct);
        await Anonymisierungshilfe.TexteAsync(markierungen, m => m.Id, m => m.Name, a.Text, ct);
        await Anonymisierungshilfe.KontenAsync(db.Absuche.Where(x => x.EinsatzId == a.EinsatzId), x => x.KontoId, a.Pseudonym, ct);
    }
}

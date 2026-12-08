using Microsoft.EntityFrameworkCore;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Checklisten.Infrastructure.Persistenz;

/// <summary>Checklistenläufe und Mängel eines beendeten Einsatzes anonymisieren (LO-07).</summary>
internal sealed class ChecklistenAnonymisierung(ChecklistenDbContext db) : IEinsatzAnonymisierung
{
    public async Task AnonymisierenAsync(Anonymisierungsauftrag a, CancellationToken ct)
    {
        var laeufe = db.Laeufe.Where(l => l.EinsatzId == a.EinsatzId);
        var maengel = db.Maengel.Where(m => m.EinsatzId == a.EinsatzId);
        switch (a.Stufe)
        {
            case Anonymisierungsstufen.Protokoll or Anonymisierungsstufen.Teilnahmen:
                await Anonymisierungshilfe.KontenAsync(laeufe, l => l.KontoId, a.Pseudonym, ct);
                await Anonymisierungshilfe.KontenAsync(laeufe, l => l.ErledigtVon, a.Pseudonym, ct);
                await Anonymisierungshilfe.KontenAsync(maengel, m => m.KontoId, a.Pseudonym, ct);
                await Anonymisierungshilfe.TexteAsync(maengel, m => m.Id, m => m.Bemerkung, a.Text, ct);
                break;

            case Anonymisierungsstufen.Freitexte:
                await maengel.Where(m => m.Bemerkung != string.Empty)
                    .ExecuteUpdateAsync(u => u.SetProperty(m => m.Bemerkung, Anonymisierungsauftrag.Entfernt), ct);
                break;
        }
    }
}

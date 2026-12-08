using Microsoft.EntityFrameworkCore;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Dokumente.Infrastructure.Persistenz;

/// <summary>Fotos eines beendeten Einsatzes anonymisieren oder löschen (LO-07).</summary>
internal sealed class FotoAnonymisierung(DokumenteDbContext db) : IEinsatzAnonymisierung
{
    public async Task AnonymisierenAsync(Anonymisierungsauftrag a, CancellationToken ct)
    {
        var fotos = db.Fotos.Where(f => f.EinsatzId == a.EinsatzId);
        switch (a.Stufe)
        {
            case Anonymisierungsstufen.Protokoll or Anonymisierungsstufen.Teilnahmen:
                await Anonymisierungshilfe.KontenAsync(fotos, f => f.KontoId, a.Pseudonym, ct);
                await Anonymisierungshilfe.TexteAsync(fotos, f => f.Id, f => f.Bemerkung, a.Text, ct);
                break;

            case Anonymisierungsstufen.Freitexte:
                await fotos.Where(f => f.Bemerkung != null && f.Bemerkung != string.Empty)
                    .ExecuteUpdateAsync(u => u.SetProperty(f => f.Bemerkung, Anonymisierungsauftrag.Entfernt), ct);
                break;

            case Anonymisierungsstufen.Fotos:
                var ids = fotos.Select(f => f.Id);
                await db.Fotodaten.Where(d => ids.Contains(d.Id)).ExecuteDeleteAsync(ct);
                await fotos.ExecuteDeleteAsync(ct);
                break;
        }
    }
}

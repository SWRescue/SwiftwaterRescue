using Microsoft.EntityFrameworkCore;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Kommunikation.Infrastructure.Persistenz;

/// <summary>Durchsagen und Gastlinks eines beendeten Einsatzes anonymisieren (LO-07).</summary>
internal sealed class FunkAnonymisierung(KommunikationDbContext db) : IEinsatzAnonymisierung
{
    public const string Gast = "Gast";

    public async Task AnonymisierenAsync(Anonymisierungsauftrag a, CancellationToken ct)
    {
        var durchsagen = db.Durchsagen.Where(d => d.EinsatzId == a.EinsatzId);
        switch (a.Stufe)
        {
            case Anonymisierungsstufen.Sprache:
                var ids = durchsagen.Select(d => d.Id);
                await db.Aufnahmen.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync(ct);
                await durchsagen.ExecuteUpdateAsync(u => u.SetProperty(d => d.Aufnahme, false), ct);
                break;

            case Anonymisierungsstufen.Protokoll or Anonymisierungsstufen.Teilnahmen:
                await Anonymisierungshilfe.KontenAsync(durchsagen, d => d.KontoId, a.Pseudonym, ct);
                foreach (var konto in await durchsagen.Where(d => d.KontoId != null).Select(d => d.KontoId!.Value).Distinct().ToListAsync(ct))
                {
                    var name = a.Bezeichnung(konto);
                    await durchsagen.Where(d => d.KontoId == konto).ExecuteUpdateAsync(u => u.SetProperty(d => d.Name, name), ct);
                }

                await Anonymisierungshilfe.TexteAsync(durchsagen, d => d.Id, d => d.Transkript, a.Text, ct);
                await Anonymisierungshilfe.KontenAsync(db.Gastlinks.Where(g => g.EinsatzId == a.EinsatzId), g => g.ErstelltVon, a.Pseudonym, ct);
                break;

            case Anonymisierungsstufen.Freitexte:
                await durchsagen.Where(d => d.Transkript != null).ExecuteUpdateAsync(u => u.SetProperty(d => d.Transkript, Anonymisierungsauftrag.Entfernt), ct);
                await durchsagen.Where(d => d.KontoId == null).ExecuteUpdateAsync(u => u.SetProperty(d => d.Name, Gast), ct);
                await db.Gastlinks.Where(g => g.EinsatzId == a.EinsatzId).ExecuteUpdateAsync(u => u.SetProperty(g => g.Name, Gast), ct);
                break;
        }
    }
}

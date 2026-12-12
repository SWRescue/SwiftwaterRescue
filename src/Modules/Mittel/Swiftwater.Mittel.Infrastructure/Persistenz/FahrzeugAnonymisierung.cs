using Microsoft.EntityFrameworkCore;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Infrastructure.Persistenz;

/// <summary>Sichtungen und Personen im Fahrzeug eines beendeten Einsatzes anonymisieren (FZ-10, LO-07).</summary>
internal sealed class FahrzeugAnonymisierung(MittelDbContext db) : IEinsatzAnonymisierung
{
    public async Task AnonymisierenAsync(Anonymisierungsauftrag a, CancellationToken ct)
    {
        var sichtungen = db.Fahrzeugsichtungen.Where(x => x.EinsatzId == a.EinsatzId);
        if (a.Stufe is Anonymisierungsstufen.Replay or Anonymisierungsstufen.Aufzeichnung)
        {
            // Die Sichtungen sind Standorte der meldenden Personen
            await sichtungen.ExecuteDeleteAsync(ct);
        }

        if (a.Stufe is Anonymisierungsstufen.Teilnahmen or Anonymisierungsstufen.Replay)
        {
            // Die Person vom Verbund lösen
            await db.Insassen.Where(x => x.EinsatzId == a.EinsatzId).ExecuteDeleteAsync(ct);
        }

        if (Anonymisierungshilfe.KontenErsetzen(a.Stufe))
        {
            await Anonymisierungshilfe.KontenAsync(sichtungen, x => x.KontoId, a.Pseudonym, ct);
        }
    }
}

/// <summary>Wer nicht mehr teilnimmt, ist in keinem Fahrzeug mehr (FZ-09).</summary>
internal sealed class FahrzeugTeilnahmeEnde(MittelDbContext db) : ITeilnahmeBeendet
{
    public Task BeendetAsync(Guid einsatzId, Guid? kontoId, CancellationToken ct) =>
        db.Insassen.Where(x => x.EinsatzId == einsatzId && (kontoId == null || x.KontoId == kontoId)).ExecuteDeleteAsync(ct);
}

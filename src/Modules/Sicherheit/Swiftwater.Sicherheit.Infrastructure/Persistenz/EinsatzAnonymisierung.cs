using Microsoft.EntityFrameworkCore;
using Swiftwater.Infrastructure.Datenbank;
using Swiftwater.SharedKernel;

namespace Swiftwater.Sicherheit.Infrastructure.Persistenz;

/// <summary>Notrufe, Totmann, Zustände und Wasserzeiten eines beendeten Einsatzes anonymisieren (LO-07).</summary>
internal sealed class SicherheitAnonymisierung(SicherheitDbContext db) : IEinsatzAnonymisierung
{
    public async Task AnonymisierenAsync(Anonymisierungsauftrag a, CancellationToken ct)
    {
        var notrufe = db.Notrufe.Where(x => x.EinsatzId == a.EinsatzId);
        var totmann = db.Totmann.Where(x => x.EinsatzId == a.EinsatzId);
        var zustaende = db.Zustaende.Where(x => x.EinsatzId == a.EinsatzId);
        var wasserzeiten = db.Wasserzeiten.Where(x => x.EinsatzId == a.EinsatzId);

        if (a.Stufe is Anonymisierungsstufen.Replay or Anonymisierungsstufen.Teilnahmen)
        {
            // Standorte gehören zum Bewegungsprofil; ohne Aufzeichnung entfallen sie mit den Teilnahmen
            await notrufe.ExecuteUpdateAsync(u => u.SetProperty(x => x.Breite, (double?)null).SetProperty(x => x.Laenge, (double?)null), ct);
            await totmann.ExecuteUpdateAsync(u => u.SetProperty(x => x.Breite, (double?)null).SetProperty(x => x.Laenge, (double?)null), ct);
            await zustaende.ExecuteUpdateAsync(u => u.SetProperty(x => x.AnkerBreite, (double?)null).SetProperty(x => x.AnkerLaenge, (double?)null), ct);
        }

        if (!Anonymisierungshilfe.KontenErsetzen(a.Stufe))
        {
            return;
        }

        await Anonymisierungshilfe.KontenAsync(notrufe, x => x.KontoId, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(notrufe, x => x.QuittiertVon, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(notrufe, x => x.BeendetVon, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(totmann, x => x.KontoId, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(totmann, x => x.BeendetVon, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(zustaende, x => x.KontoId, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(wasserzeiten, x => x.KontoId, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(wasserzeiten, x => x.GestartetVon, a.Pseudonym, ct);
        await Anonymisierungshilfe.KontenAsync(wasserzeiten, x => x.BeendetVon, a.Pseudonym, ct);
    }
}

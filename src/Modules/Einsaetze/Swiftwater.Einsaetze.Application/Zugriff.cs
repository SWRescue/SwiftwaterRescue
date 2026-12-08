using Swiftwater.Einsaetze.Contracts;
using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Zugriff des Moduls Lage auf Einsätze nach den Regeln des Einsatz-Kerns.</summary>
internal sealed class EinsatzZugriff(EinsatzDienst dienst) : IEinsatzZugriff
{
    public async Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var k = geladen.Wert;
        var rettlinge = (await dienst.Speicher.RettlingeAsync(einsatzId, ct))
            .Where(r => !r.Entfernt)
            .Select(r => new RettlingKurzDto(r.Id, r.Nummer, r.Stand))
            .ToList();
        return new EinsatzZugriffDto(k.Einsatz.Id, k.Einsatz.EinsatztypId, k.Einsatz.Alarmzeit, k.Einsatz.Laeuft, k.Leitung, k.Teilnehmend, k.Funktionen, rettlinge);
    }

    public async Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
    {
        dienst.Loggen(einsatzId, kontoId, art, daten);
        await dienst.Speicher.SpeichernAsync(ct);
    }

    public Task GeaendertAsync(Guid einsatzId, CancellationToken ct) => dienst.Meldungen.GeaendertAsync(einsatzId, ct);
}

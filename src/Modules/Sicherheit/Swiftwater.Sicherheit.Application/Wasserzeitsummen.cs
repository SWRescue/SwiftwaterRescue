using Swiftwater.Einsaetze.Contracts;

namespace Swiftwater.Sicherheit.Application;

/// <summary>Summe der abgeschlossenen Wasserzeiten je Einsatz und Person für die Statistik pro Person (WZT-08).</summary>
internal sealed class Wasserzeitsummen(ISicherheitsSpeicher speicher) : IWasserzeitsummen
{
    public async Task<IReadOnlyDictionary<(Guid Einsatz, Guid Konto), double>> SekundenAsync(
        IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct)
    {
        if (einsatzIds.Count == 0)
        {
            return new Dictionary<(Guid, Guid), double>();
        }

        var zeiten = await speicher.WasserzeitenAsync(einsatzIds, kontoId, ct);
        return zeiten.Where(w => w.Ende is not null)
            .GroupBy(w => (w.EinsatzId, w.KontoId))
            .ToDictionary(g => g.Key, g => Math.Round(g.Sum(w => (w.Ende!.Value - w.Start).TotalSeconds)));
    }
}

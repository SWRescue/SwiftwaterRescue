using Swiftwater.Lage.Contracts;

namespace Swiftwater.Lage.Application;

/// <summary>Markierungen mit Lebensdauer und PLS für das Replay (AR-04); das Suchgebiet wird nicht gezeichnet.</summary>
internal sealed class Lageverlauf(ILageSpeicher speicher) : ILageverlauf
{
    public async Task<LageverlaufDto> VerlaufAsync(Guid einsatzId, CancellationToken ct)
    {
        var markierungen = (await speicher.AlleMarkierungenAsync(einsatzId, ct))
            .Select(m => new LageverlaufMarkierung(m.Id, m.Form.AlsDto(), m.Name, m.Farbe, m.Symbol, m.Punkte.AlsDto(), m.Erstellt, m.Entfernt))
            .ToList();
        var pls = new List<LageverlaufPls>();
        if (await speicher.LageAsync(einsatzId, ct) is { } lage)
        {
            if (lage is { PlsBreite: { } b, PlsLaenge: { } l })
            {
                pls.Add(new LageverlaufPls(null, b, l, lage.PlsZeit));
            }

            pls.AddRange(lage.Rettlinge.Select(r => new LageverlaufPls(r.RettlingId, r.Breite, r.Laenge, r.Zeit)));
        }

        return new LageverlaufDto(markierungen, pls);
    }
}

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

/// <summary>Aktueller Stand für das Lagebild (LO-21).</summary>
internal sealed class Lagestand(ILageSpeicher speicher) : ILagestand
{
    public async Task<LagestandDto> StandAsync(Guid einsatzId, CancellationToken ct)
    {
        var lage = await speicher.LageAsync(einsatzId, ct);
        var markierungen = (await speicher.MarkierungenAsync(einsatzId, ct)).Select(m => m.AlsDto()).ToList();
        var pls = lage is { PlsBreite: { } b, PlsLaenge: { } l } ? new PlsDto(b, l, lage.PlsZeit ?? DateTimeOffset.MinValue, lage.PlsZeit is null) : null;
        IReadOnlyList<RettlingPlsDto> rettlinge = lage is null ? [] : [.. lage.Rettlinge.Select(r => new RettlingPlsDto(r.RettlingId, r.Breite, r.Laenge, r.Zeit))];
        return new LagestandDto(pls, rettlinge, lage?.Fliessgeschwindigkeit, markierungen);
    }

    public async Task<IReadOnlyList<FesterStandortKurzDto>> FesteStandorteAsync(CancellationToken ct)
    {
        var aus = (await speicher.KategorienAsync(ct)).Where(k => !k.Eingeblendet).Select(k => k.Id).ToHashSet();
        return [.. (await speicher.StandorteAsync(ct))
            .Where(s => s.Aktiv && (s.KategorieId is not { } k || !aus.Contains(k)))
            .Select(s => new FesterStandortKurzDto(s.Id, s.Name, s.Kuerzel, s.Farbe, s.Form.AlsDto(), s.Punkte.AlsDto(), s.Breite, s.Laenge))];
    }
}

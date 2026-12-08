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

    public async Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct)
    {
        var geladen = await dienst.LadenAsync(akteur, einsatzId, ct);
        if (!geladen.IstErfolg)
        {
            return geladen.Fehler!;
        }

        var k = geladen.Wert;
        var namen = (await dienst.MitgliederAsync(ct)).ToDictionary(m => m.KontoId, m => m.Name);
        IReadOnlyList<EinsatzkraftStandDto> liste = [.. k.Aktive.Select(t => new EinsatzkraftStandDto(
            t.KontoId,
            namen.GetValueOrDefault(t.KontoId, "?"),
            k.IstLeitung(t.KontoId),
            t.EinrueckoptionId,
            t.SpezialrolleId,
            k.Konfig.Einrueckoptionen.FirstOrDefault(o => o.Id == t.EinrueckoptionId)?.StandortTeilen == true,
            t.Breite,
            t.Laenge,
            t.StandortZeit,
            t.StandortManuell))];
        return Result<IReadOnlyList<EinsatzkraftStandDto>>.Erfolg(liste);
    }

    public async Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct)
    {
        var einsatz = await dienst.Speicher.EinsatzAsync(einsatzId, ct);
        await dienst.MeldenAsync(konten, new MeldungDto(art, string.Empty, einsatzId, stufe, titel, text, einsatz?.Typfarbe, null), ct);
    }
}

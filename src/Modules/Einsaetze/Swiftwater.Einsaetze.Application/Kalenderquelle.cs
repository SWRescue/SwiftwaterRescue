using Swiftwater.Einsaetze.Domain;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Einsaetze.Application;

/// <summary>
/// Einsätze im Kalender (EI-40): eigene Teilnahmen, mit dem Recht «Alle Einsätze auswerten» alle; die Meldung nur, wenn
/// die «Einsicht für Einsatzkräfte» eingeschaltet ist oder das Recht besteht.
/// </summary>
internal sealed class EinsatzKalenderquelle(EinsatzDienst dienst) : IKalenderQuelle
{
    public async Task<IReadOnlyList<KalenderEintragDto>> EintraegeAsync(Guid akteur, DateTimeOffset von, DateTimeOffset bis, CancellationToken ct)
    {
        var alle = (await dienst.RechteAsync(akteur, ct)).Hat(Rechte.AlleEinsaetzeAuswerten);
        var einsaetze = (await dienst.Speicher.EinsaetzeAsync(von, ct)).Where(e => e.Alarmzeit >= von && e.Alarmzeit < bis).ToList();
        if (einsaetze.Count == 0)
        {
            return [];
        }

        var eigene = (await dienst.Speicher.TeilnahmenVonAsync(akteur, ct)).Select(t => t.EinsatzId).ToHashSet();
        var meldung = alle || (await Auswertungshilfe.EinsichtAsync(dienst, ct)).Art != Einsichtsart.Aus;
        return [.. einsaetze
            .Where(e => alle || eigene.Contains(e.Id))
            .Select(e => new KalenderEintragDto(
                "einsatz", akteur, e.Alarmzeit, e.Beendet, e.Typname, meldung ? e.Meldung : null, Statistik.IstUebung(e) ? "uebung" : null, e.Id))];
    }
}

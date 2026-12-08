using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Application;

/// <summary>
/// Markierungen aus Einsatzkonzepten (KZ-05, KZ-06, KZ-09): gewöhnliche Markierungen mit Herkunft, Log wie von Hand.
/// Die Rechte (Einsatzleitung, Funktion «Einsatzkonzepte») prüft das Modul Konzepte.
/// </summary>
internal sealed class Konzeptlage(ILageSpeicher speicher, IEinsatzZugriff einsaetze, TimeProvider zeit) : IKonzeptlage
{
    public async Task<Result<Guid>> MarkierungAsync(Guid einsatzId, Guid? akteur, KonzeptmarkierungAnfrage daten, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(daten);
        var einstellungen = await speicher.EinstellungenAsync(ct);
        var symbol = daten.Form == Lageform.Punkt && daten.Symbol is { Length: > 0 } s
            ? einstellungen.AktiveSymbole.FirstOrDefault(a => a.Schluessel == s)
            : null;
        var gesetzt = Markierung.Setzen(einsatzId, daten.Form.AlsForm(), daten.Name, daten.Farbe, symbol, daten.Punkte.AlsKoordinaten(), akteur, zeit.GetUtcNow());
        if (!gesetzt.IstErfolg)
        {
            return gesetzt.Fehler!;
        }

        var m = gesetzt.Wert;
        m.AusKonzept(daten.KonzeptId, daten.ElementId, daten.AuftragRolleId);
        speicher.Hinzufuegen(m);
        await speicher.SpeichernAsync(ct);
        await einsaetze.LoggenAsync(einsatzId, akteur, Abbildung.Logart(m), Abbildung.Logdaten(m), ct);
        return m.Id;
    }

    public async Task<IReadOnlyList<EinsatzmarkierungDto>> MarkierungenAsync(Guid einsatzId, CancellationToken ct) =>
        [.. (await speicher.MarkierungenAsync(einsatzId, ct))
            .Select(m => new EinsatzmarkierungDto(m.Id, m.KonzeptId, m.KonzeptElementId, m.Form.AlsDto(), m.Name, m.Farbe, m.Symbol, m.Punkte.AlsDto()))];

    public async Task<int> KonzeptEntfernenAsync(Guid einsatzId, Guid konzeptId, Guid? akteur, CancellationToken ct)
    {
        var weg = (await speicher.MarkierungenAsync(einsatzId, ct)).Where(m => m.KonzeptId == konzeptId).ToList();
        if (weg.Count == 0)
        {
            return 0;
        }

        var jetzt = zeit.GetUtcNow();
        foreach (var m in weg)
        {
            m.Entfernen(jetzt);
        }

        await speicher.SpeichernAsync(ct);
        foreach (var m in weg)
        {
            var art = m.Form switch { Form.Linie => "linie_entfernt", Form.Bereich => "bereich_entfernt", _ => "markierung_entfernt" };
            await einsaetze.LoggenAsync(einsatzId, akteur, art, new Dictionary<string, string> { ["name"] = m.Name }, ct);
        }

        return weg.Count;
    }
}

using Swiftwater.Einsaetze.Contracts;

namespace Swiftwater.Checklisten.Application;

/// <summary>Checklisten und Mängel für das After Action Review (Abschnitt «chk»).</summary>
internal sealed class ChecklistenReviewquelle(IChecklistenSpeicher speicher) : IReviewquelle
{
    public string Abschnitt => "chk";

    public async Task<IReadOnlyList<ReviewtabelleDto>> TabellenAsync(Guid einsatzId, CancellationToken ct)
    {
        var laeufe = await speicher.EinsatzlaeufeAsync(einsatzId, ct);
        if (laeufe.Count == 0)
        {
            return [];
        }

        var tabellen = new List<ReviewtabelleDto>
        {
            new(
                Abschnitt,
                "review.abschnitt_chk",
                ["review.chk_liste", "review.chk_person", "review.chk_zeitpunkt", "review.chk_erledigt"],
                [.. laeufe.OrderBy(l => l.Erstellt).ThenBy(l => l.Id).Select(l => (IReadOnlyList<ReviewzelleDto>)
                [
                    new(Text: l.Name),
                    new(Person: l.KontoId),
                    new(Text: "checklisten.zeitpunkt." + l.Zeitpunkt, Schluessel: true),
                    new(Zeit: l.Erledigt),
                ])]),
        };
        var maengel = await speicher.MaengelAsync([.. laeufe.Select(l => l.Id)], ct);
        if (maengel.Count > 0)
        {
            tabellen.Add(new(
                Abschnitt,
                "review.chk_maengel",
                ["review.chk_liste", "review.chk_punkt", "review.chk_bemerkung", "review.chk_person", "review.chk_gemeldet", "review.chk_relevant"],
                [.. maengel.OrderBy(m => m.Gemeldet).ThenBy(m => m.Id).Select(m => (IReadOnlyList<ReviewzelleDto>)
                [
                    new(Text: m.Liste),
                    new(Text: m.Punkt),
                    new(Text: m.Bemerkung, Freitext: true),
                    new(Person: m.KontoId),
                    new(Zeit: m.Gemeldet),
                    new(Text: m.Einsatzrelevant ? "review.ja" : "review.nein", Schluessel: true),
                ])]));
        }

        return tabellen;
    }
}

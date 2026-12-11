using Swiftwater.Einsaetze.Contracts;

namespace Swiftwater.Sicherheit.Application;

/// <summary>Wasserzeiten für das After Action Review (Abschnitt «wt»).</summary>
internal sealed class WasserzeitReviewquelle(ISicherheitsSpeicher speicher) : IReviewquelle
{
    public string Abschnitt => "wt";

    public async Task<IReadOnlyList<ReviewtabelleDto>> TabellenAsync(Guid einsatzId, CancellationToken ct)
    {
        var zeiten = await speicher.WasserzeitenAsync(einsatzId, false, ct);
        if (zeiten.Count == 0)
        {
            return [];
        }

        var zeilen = zeiten.OrderBy(w => w.Start).ThenBy(w => w.Id)
            .Select(w => (IReadOnlyList<ReviewzelleDto>)
            [
                new(Person: w.KontoId),
                new(Zeit: w.Start),
                new(Zeit: w.Ende),
                new(Sekunden: w.Ende is { } e ? Math.Round((e - w.Start).TotalSeconds) : null),
                new(Text: "sicherheit.schutz." + w.Kaelteschutz, Schluessel: true),
                new(Text: w.Grad is { } g ? g.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " °C" : null),
                new(Text: w.Automatisch ? "review.wt_automatisch" : "review.wt_manuell", Schluessel: true),
            ])
            .ToList();
        return
        [
            new ReviewtabelleDto(
                Abschnitt,
                "review.abschnitt_wt",
                ["review.wt_person", "review.wt_start", "review.wt_ende", "review.wt_dauer", "review.wt_schutz", "review.wt_grad", "review.wt_art"],
                zeilen),
        ];
    }
}

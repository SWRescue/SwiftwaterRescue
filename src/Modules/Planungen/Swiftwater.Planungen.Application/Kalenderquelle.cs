using Swiftwater.Organisation.Contracts;

namespace Swiftwater.Planungen.Application;

/// <summary>
/// Übungen im Kalender (EI-40): Planungen aus dem Übungsplan mit dem eigenen Stand der Anmeldung; die Übungsleitung
/// sieht alle ihre Planungen mit Datum, auch ausserhalb des Plans.
/// </summary>
internal sealed class PlanungKalenderquelle(IPlanungenSpeicher speicher) : IKalenderQuelle
{
    public async Task<IReadOnlyList<KalenderEintragDto>> EintraegeAsync(Guid akteur, DateTimeOffset von, DateTimeOffset bis, CancellationToken ct)
    {
        var planungen = (await speicher.PlanungenAsync(ct))
            .Where(p => p.Beginn is { } b && b < bis && (p.Ende ?? b) >= von && (p.ImPlan || p.Uebungsleitung.Contains(akteur)))
            .ToList();
        if (planungen.Count == 0)
        {
            return [];
        }

        var meine = (await speicher.AnmeldungenVonAsync(akteur, ct)).ToDictionary(a => a.PlanungId);
        return [.. planungen.Select(p => new KalenderEintragDto(
            "uebung",
            akteur,
            p.Beginn!.Value,
            p.Ende,
            p.Titel,
            p.Ort,
            meine.TryGetValue(p.Id, out var a) ? (a.Teilnahme ? "angemeldet" : "abgemeldet") : p.Uebungsleitung.Contains(akteur) ? "leitung" : null,
            p.Id))];
    }
}

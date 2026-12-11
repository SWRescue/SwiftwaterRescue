using Microsoft.EntityFrameworkCore;
using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Infrastructure.Persistenz;

internal sealed class EinsatzSpeicher(EinsatzDbContext db) : IEinsatzSpeicher
{
    public Task<Einsatz?> EinsatzAsync(Guid id, CancellationToken ct) => db.Einsaetze.FirstOrDefaultAsync(e => e.Id == id, ct);

    public async Task<IReadOnlyList<Einsatz>> EinsaetzeAsync(DateTimeOffset beendetSeit, CancellationToken ct) =>
        await db.Einsaetze.Where(e => e.Beendet == null || e.Beendet >= beendetSeit).ToListAsync(ct);

    public async Task<IReadOnlyList<Teilnahme>> TeilnahmenAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        await db.Teilnahmen.Where(t => einsatzIds.Contains(t.EinsatzId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Teilnahme>> AktiveTeilnahmenAsync(Guid kontoId, CancellationToken ct) =>
        await db.Teilnahmen.Where(t => t.KontoId == kontoId && t.Ausgetreten == null
            && db.Einsaetze.Any(e => e.Id == t.EinsatzId && e.Beendet == null)).ToListAsync(ct);

    public async Task<IReadOnlyList<Nachricht>> NachrichtenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Nachrichten.Where(n => n.EinsatzId == einsatzId).ToListAsync(ct);

    public Task<Lesestand?> LesestandAsync(Guid einsatzId, Guid kontoId, CancellationToken ct) =>
        db.Lesestaende.FirstOrDefaultAsync(l => l.EinsatzId == einsatzId && l.KontoId == kontoId, ct);

    public async Task<IReadOnlyList<Rettling>> RettlingeAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Rettlinge.Where(r => r.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task<IReadOnlyList<Externe>> ExterneAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Externe.Where(x => x.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task<IReadOnlyList<Logeintrag>> LogAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Log.Where(l => l.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task<IReadOnlyList<Einsatz>> AufgezeichneteAsync(CancellationToken ct) =>
        await db.Einsaetze.Where(e => e.Aufgezeichnet).OrderByDescending(e => e.Alarmzeit).ToListAsync(ct);

    public async Task<IReadOnlyList<Einsatz>> BeendeteAsync(DateTimeOffset? von, DateTimeOffset? bis, CancellationToken ct) =>
        await db.Einsaetze.AsNoTracking()
            .Where(e => e.Beendet != null && (von == null || e.Alarmzeit >= von) && (bis == null || e.Alarmzeit <= bis))
            .OrderByDescending(e => e.Alarmzeit).ToListAsync(ct);

    public async Task<IReadOnlyList<Teilnahme>> TeilnahmenVonAsync(Guid kontoId, CancellationToken ct) =>
        await db.Teilnahmen.AsNoTracking().Where(t => t.KontoId == kontoId).ToListAsync(ct);

    public async Task<IReadOnlyList<Spurpunkt>> PersonenspurenAsync(IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct)
    {
        var bezug = kontoId?.ToString();
        return await db.Spurpunkte.AsNoTracking()
            .Where(p => einsatzIds.Contains(p.EinsatzId) && p.Art == Spurart.Person && (bezug == null || p.Bezug == bezug))
            .OrderBy(p => p.Zeit).ThenBy(p => p.Id).ToListAsync(ct);
    }

    public async Task<IReadOnlyDictionary<Guid, int>> RettlingeZahlAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        await db.Rettlinge.Where(r => einsatzIds.Contains(r.EinsatzId) && !r.Entfernt)
            .GroupBy(r => r.EinsatzId).Select(g => new { g.Key, Anzahl = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Anzahl, ct);

    public Task<Einsichtseinstellung?> EinsichtAsync(CancellationToken ct) => db.Einsichtseinstellungen.FirstOrDefaultAsync(ct);

    public void Hinzufuegen(Einsichtseinstellung einstellung) => db.Einsichtseinstellungen.Add(einstellung);

    public async Task<IReadOnlyList<Aufzeichnungsabschnitt>> AbschnitteAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Aufzeichnungsabschnitte.Where(a => a.EinsatzId == einsatzId).OrderBy(a => a.Von).ToListAsync(ct);

    public async Task<IReadOnlyList<Spurpunkt>> SpurpunkteAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Spurpunkte.AsNoTracking().Where(p => p.EinsatzId == einsatzId).OrderBy(p => p.Zeit).ThenBy(p => p.Id).ToListAsync(ct);

    public Task<DateTimeOffset?> LetzterSpurpunktAsync(Guid einsatzId, string bezug, CancellationToken ct) =>
        db.Spurpunkte.Where(p => p.EinsatzId == einsatzId && p.Bezug == bezug).MaxAsync(p => (DateTimeOffset?)p.Zeit, ct);

    public Task<Anonymisierungseinstellung?> AnonymisierungAsync(CancellationToken ct) =>
        db.Anonymisierungseinstellungen.FirstOrDefaultAsync(ct);

    public void Hinzufuegen(Anonymisierungseinstellung einstellung) => db.Anonymisierungseinstellungen.Add(einstellung);

    public async Task<IReadOnlyList<Lesestand>> LesestaendeAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Lesestaende.Where(l => l.EinsatzId == einsatzId).ToListAsync(ct);

    public async Task PersonenspurErsetzenAsync(Guid einsatzId, string alt, string? neu, CancellationToken ct)
    {
        var punkte = db.Spurpunkte.Where(p => p.EinsatzId == einsatzId && p.Art == Spurart.Person && p.Bezug == alt);
        if (neu is null)
        {
            await punkte.ExecuteDeleteAsync(ct);
        }
        else
        {
            await punkte.ExecuteUpdateAsync(u => u.SetProperty(p => p.Bezug, neu), ct);
        }
    }

    public async Task AufzeichnungLoeschenAsync(Guid einsatzId, CancellationToken ct)
    {
        await db.Spurpunkte.Where(p => p.EinsatzId == einsatzId).ExecuteDeleteAsync(ct);
        await db.Aufzeichnungsabschnitte.Where(a => a.EinsatzId == einsatzId).ExecuteDeleteAsync(ct);
    }

    public async Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct) =>
        await db.Teilnahmen.AnyAsync(t => t.KontoId == kontoId, ct)
        || await db.Einsaetze.AnyAsync(e => e.GestartetVon == kontoId || e.BeendetVon == kontoId, ct)
        || await db.Nachrichten.AnyAsync(n => n.KontoId == kontoId, ct)
        || await db.Log.AnyAsync(l => l.KontoId == kontoId, ct);

    public Task<Revieweinrichtung?> RevieweinrichtungAsync(CancellationToken ct) => db.Revieweinrichtungen.FirstOrDefaultAsync(ct);

    public void Hinzufuegen(Revieweinrichtung einrichtung) => db.Revieweinrichtungen.Add(einrichtung);

    public Task<Review?> ReviewAsync(Guid einsatzId, CancellationToken ct) => db.Reviews.FirstOrDefaultAsync(r => r.EinsatzId == einsatzId, ct);

    public async Task<IReadOnlyList<Review>> ReviewsAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        await db.Reviews.AsNoTracking().Where(r => einsatzIds.Contains(r.EinsatzId)).ToListAsync(ct);

    public void Hinzufuegen(Review review) => db.Reviews.Add(review);

    public async Task<IReadOnlyList<ReviewbildInfo>> ReviewbilderAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Reviewbilder.Where(b => b.EinsatzId == einsatzId).OrderBy(b => b.Id)
            .Select(b => new ReviewbildInfo(b.Id, b.FeldId, b.Beschriftung, b.Breite, b.Hoehe)).ToListAsync(ct);

    public async Task<IReadOnlyList<Reviewbild>> ReviewbilderMitInhaltAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Reviewbilder.AsNoTracking().Where(b => b.EinsatzId == einsatzId).OrderBy(b => b.Id).ToListAsync(ct);

    public Task<Reviewbild?> ReviewbildAsync(Guid einsatzId, Guid bildId, CancellationToken ct) =>
        db.Reviewbilder.FirstOrDefaultAsync(b => b.EinsatzId == einsatzId && b.Id == bildId, ct);

    public void Hinzufuegen(Reviewbild bild) => db.Reviewbilder.Add(bild);

    public void Entfernen(Reviewbild bild) => db.Reviewbilder.Remove(bild);

    public async Task<IReadOnlySet<Guid>> ReviewGesichertAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        (await db.Reviewsicherungen.Where(r => einsatzIds.Contains(r.EinsatzId)).Select(r => r.EinsatzId).ToListAsync(ct)).ToHashSet();

    public Task<Reviewsicherung?> ReviewsicherungAsync(Guid einsatzId, CancellationToken ct) =>
        db.Reviewsicherungen.AsNoTracking().FirstOrDefaultAsync(r => r.EinsatzId == einsatzId, ct);

    public void Hinzufuegen(Reviewsicherung sicherung) => db.Reviewsicherungen.Add(sicherung);

    public Task<Feedbackanfrage?> FeedbackanfrageAsync(Guid einsatzId, CancellationToken ct) =>
        db.Feedbackanfragen.FirstOrDefaultAsync(a => a.EinsatzId == einsatzId, ct);

    public async Task<IReadOnlyList<Feedbackanfrage>> OffeneFeedbackanfragenAsync(DateTimeOffset jetzt, CancellationToken ct) =>
        await db.Feedbackanfragen.AsNoTracking().Where(a => a.Geschlossen == null && a.Bis > jetzt).ToListAsync(ct);

    public async Task<IReadOnlyList<Feedbackantwort>> FeedbackantwortenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Feedbackantworten.Where(a => a.EinsatzId == einsatzId).OrderBy(a => a.Erstellt).ThenBy(a => a.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<Feedbackantwort>> FeedbackantwortenVonAsync(Guid kontoId, IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        await db.Feedbackantworten.Where(a => a.KontoId == kontoId && einsatzIds.Contains(a.EinsatzId)).ToListAsync(ct);

    public void Hinzufuegen(Feedbackanfrage anfrage) => db.Feedbackanfragen.Add(anfrage);

    public Task<OeffentlicherLink?> OeffentlicherLinkAsync(string tokenHash, CancellationToken ct) =>
        db.OeffentlicheLinks.FirstOrDefaultAsync(l => l.TokenHash == tokenHash, ct);

    public Task<OeffentlicherLink?> OeffentlicherLinkVonEinsatzAsync(Guid einsatzId, CancellationToken ct) =>
        db.OeffentlicheLinks.FirstOrDefaultAsync(l => l.EinsatzId == einsatzId, ct);

    public Task<OeffentlicherLink?> OeffentlicherLinkVonPlanungAsync(Guid planungId, CancellationToken ct) =>
        db.OeffentlicheLinks.FirstOrDefaultAsync(l => l.PlanungId == planungId && l.EinsatzId == null, ct);

    public void Hinzufuegen(OeffentlicherLink link) => db.OeffentlicheLinks.Add(link);

    public void Entfernen(OeffentlicherLink link) => db.OeffentlicheLinks.Remove(link);

    public void Hinzufuegen(Feedbackantwort antwort) => db.Feedbackantworten.Add(antwort);

    public void Entfernen(Feedbackantwort antwort) => db.Feedbackantworten.Remove(antwort);

    public void Hinzufuegen(Einsatz einsatz) => db.Einsaetze.Add(einsatz);

    public void Hinzufuegen(Teilnahme teilnahme) => db.Teilnahmen.Add(teilnahme);

    public void Hinzufuegen(Nachricht nachricht) => db.Nachrichten.Add(nachricht);

    public void Hinzufuegen(Lesestand lesestand) => db.Lesestaende.Add(lesestand);

    public void Hinzufuegen(Rettling rettling) => db.Rettlinge.Add(rettling);

    public void Hinzufuegen(Externe externe) => db.Externe.Add(externe);

    public void Hinzufuegen(Logeintrag eintrag) => db.Log.Add(eintrag);

    public void Hinzufuegen(Aufzeichnungsabschnitt abschnitt) => db.Aufzeichnungsabschnitte.Add(abschnitt);

    public void Hinzufuegen(Spurpunkt punkt) => db.Spurpunkte.Add(punkt);

    public Task<Verbund?> VerbundAsync(Guid einsatzId, CancellationToken ct) =>
        db.Verbuende.FirstOrDefaultAsync(v => v.EinsatzId == einsatzId, ct);

    public Task<Verbund?> VerbundNachSchluesselAsync(Guid schluessel, CancellationToken ct) =>
        db.Verbuende.FirstOrDefaultAsync(v => v.Schluessel == schluessel, ct);

    public async Task<IReadOnlyList<Verbund>> VerbuendeAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct) =>
        await db.Verbuende.Where(v => einsatzIds.Contains(v.EinsatzId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Verbundnachricht>> VerbundnachrichtenAsync(Guid einsatzId, CancellationToken ct) =>
        await db.Verbundnachrichten.Where(n => n.EinsatzId == einsatzId).OrderBy(n => n.Zeit).ToListAsync(ct);

    public void Hinzufuegen(Verbund verbund) => db.Verbuende.Add(verbund);

    public void Hinzufuegen(Verbundnachricht nachricht) => db.Verbundnachrichten.Add(nachricht);

    public Task SpeichernAsync(CancellationToken ct) => db.SaveChangesAsync(ct);
}

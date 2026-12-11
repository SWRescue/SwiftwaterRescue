using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Application;

/// <summary>Einsatzdaten des Mandanten (Datenbank des Mandanten, Schema «einsatz»).</summary>
public interface IEinsatzSpeicher
{
    Task<Einsatz?> EinsatzAsync(Guid id, CancellationToken ct);

    /// <summary>Laufende und seit <paramref name="beendetSeit"/> beendete Einsätze.</summary>
    Task<IReadOnlyList<Einsatz>> EinsaetzeAsync(DateTimeOffset beendetSeit, CancellationToken ct);

    Task<IReadOnlyList<Teilnahme>> TeilnahmenAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    /// <summary>Aktive Teilnahmen des Kontos in laufenden Einsätzen (EI-36: höchstens eine).</summary>
    Task<IReadOnlyList<Teilnahme>> AktiveTeilnahmenAsync(Guid kontoId, CancellationToken ct);

    Task<IReadOnlyList<Nachricht>> NachrichtenAsync(Guid einsatzId, CancellationToken ct);

    Task<Lesestand?> LesestandAsync(Guid einsatzId, Guid kontoId, CancellationToken ct);

    Task<IReadOnlyList<Rettling>> RettlingeAsync(Guid einsatzId, CancellationToken ct);

    Task<IReadOnlyList<Externe>> ExterneAsync(Guid einsatzId, CancellationToken ct);

    Task<IReadOnlyList<Logeintrag>> LogAsync(Guid einsatzId, CancellationToken ct);

    Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Einsätze mit Aufzeichnungsdaten, neuste zuerst (AR-04).</summary>
    Task<IReadOnlyList<Einsatz>> AufgezeichneteAsync(CancellationToken ct);

    Task<IReadOnlyList<Aufzeichnungsabschnitt>> AbschnitteAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Alle Spurpunkte des Einsatzes, nach Zeit; ohne Nachverfolgung.</summary>
    Task<IReadOnlyList<Spurpunkt>> SpurpunkteAsync(Guid einsatzId, CancellationToken ct);

    Task<DateTimeOffset?> LetzterSpurpunktAsync(Guid einsatzId, string bezug, CancellationToken ct);

    /// <summary>Beendete Einsätze mit Alarm im Zeitraum (LO-02, LO-05); Grenzen eingeschlossen.</summary>
    Task<IReadOnlyList<Einsatz>> BeendeteAsync(DateTimeOffset? von, DateTimeOffset? bis, CancellationToken ct);

    /// <summary>Alle Teilnahmen einer Person, auch an laufenden Einsätzen (LO-04, LO-06).</summary>
    Task<IReadOnlyList<Teilnahme>> TeilnahmenVonAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Spurpunkte von Personen der Einsätze, nach Zeit; nur eine Person, wenn angegeben (Weg, LO-05).</summary>
    Task<IReadOnlyList<Spurpunkt>> PersonenspurenAsync(IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct);

    /// <summary>Anzahl nicht entfernter Rettlinge je Einsatz (LO-02).</summary>
    Task<IReadOnlyDictionary<Guid, int>> RettlingeZahlAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    /// <summary>Einstellung «Meine Einsätze» (LO-04, LO-12), verfolgt; null, wenn nie gespeichert.</summary>
    Task<Einsichtseinstellung?> EinsichtAsync(CancellationToken ct);

    void Hinzufuegen(Einsichtseinstellung einstellung);

    /// <summary>Einstellung der Anonymisierung oder <c>null</c> (LO-07).</summary>
    Task<Anonymisierungseinstellung?> AnonymisierungAsync(CancellationToken ct);

    void Hinzufuegen(Anonymisierungseinstellung einstellung);

    /// <summary>Lesestände eines Einsatzes (zum Anonymisieren).</summary>
    Task<IReadOnlyList<Lesestand>> LesestaendeAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Spur einer Person auf ein Pseudonym umschreiben oder, ohne <paramref name="neu"/>, löschen (Stufe «Replay»).</summary>
    Task PersonenspurErsetzenAsync(Guid einsatzId, string alt, string? neu, CancellationToken ct);

    /// <summary>Löscht Spurpunkte und Zeiträume sofort (AR-05).</summary>
    Task AufzeichnungLoeschenAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Einrichtung des After Action Review, verfolgt; null, wenn nie gespeichert (LO-13).</summary>
    Task<Revieweinrichtung?> RevieweinrichtungAsync(CancellationToken ct);

    void Hinzufuegen(Revieweinrichtung einrichtung);

    Task<Review?> ReviewAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Reviews der Einsätze, ohne Nachverfolgung (Statistik, Meine Einsätze).</summary>
    Task<IReadOnlyList<Review>> ReviewsAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    void Hinzufuegen(Review review);

    /// <summary>Bilder eines Review ohne Inhalt.</summary>
    Task<IReadOnlyList<ReviewbildInfo>> ReviewbilderAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Bilder eines Review mit Inhalt (für Dokumente).</summary>
    Task<IReadOnlyList<Reviewbild>> ReviewbilderMitInhaltAsync(Guid einsatzId, CancellationToken ct);

    Task<Reviewbild?> ReviewbildAsync(Guid einsatzId, Guid bildId, CancellationToken ct);

    void Hinzufuegen(Reviewbild bild);

    void Entfernen(Reviewbild bild);

    /// <summary>Einsätze mit gesichertem Review (LO-11).</summary>
    Task<IReadOnlySet<Guid>> ReviewGesichertAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    Task<Reviewsicherung?> ReviewsicherungAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Reviewsicherung sicherung);

    /// <summary>Anfrage nach Einsatzfeedback, verfolgt (LO-17).</summary>
    Task<Feedbackanfrage?> FeedbackanfrageAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Nicht geschlossene Anfragen mit Frist nach <paramref name="jetzt"/>, ohne Nachverfolgung.</summary>
    Task<IReadOnlyList<Feedbackanfrage>> OffeneFeedbackanfragenAsync(DateTimeOffset jetzt, CancellationToken ct);

    /// <summary>Antworten eines Einsatzes in der Reihenfolge des Eingangs, verfolgt.</summary>
    Task<IReadOnlyList<Feedbackantwort>> FeedbackantwortenAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Antworten einer Person zu den Einsätzen, verfolgt.</summary>
    Task<IReadOnlyList<Feedbackantwort>> FeedbackantwortenVonAsync(Guid kontoId, IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    void Hinzufuegen(Feedbackanfrage anfrage);

    /// <summary>Link der öffentlichen Ansicht zum Token-Hash, verfolgt (OE-01).</summary>
    Task<OeffentlicherLink?> OeffentlicherLinkAsync(string tokenHash, CancellationToken ct);

    /// <summary>Link eines Einsatzes, verfolgt.</summary>
    Task<OeffentlicherLink?> OeffentlicherLinkVonEinsatzAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Link einer Planung, die noch nicht gestartet ist, verfolgt (OE-05).</summary>
    Task<OeffentlicherLink?> OeffentlicherLinkVonPlanungAsync(Guid planungId, CancellationToken ct);

    void Hinzufuegen(OeffentlicherLink link);

    void Entfernen(OeffentlicherLink link);

    void Hinzufuegen(Feedbackantwort antwort);

    void Entfernen(Feedbackantwort antwort);

    void Hinzufuegen(Einsatz einsatz);

    void Hinzufuegen(Teilnahme teilnahme);

    void Hinzufuegen(Nachricht nachricht);

    void Hinzufuegen(Lesestand lesestand);

    void Hinzufuegen(Rettling rettling);

    void Hinzufuegen(Externe externe);

    void Hinzufuegen(Logeintrag eintrag);

    void Hinzufuegen(Aufzeichnungsabschnitt abschnitt);

    void Hinzufuegen(Spurpunkt punkt);

    /// <summary>Verknüpfung eines Einsatzes mit Partnern (PO-05) oder null.</summary>
    Task<Verbund?> VerbundAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Verknüpfung mit dem gemeinsamen Schlüssel (beim Mitglied: vom Gastgeber).</summary>
    Task<Verbund?> VerbundNachSchluesselAsync(Guid schluessel, CancellationToken ct);

    /// <summary>Einsätze mit Verknüpfung unter den angegebenen.</summary>
    Task<IReadOnlyList<Verbund>> VerbuendeAsync(IReadOnlyCollection<Guid> einsatzIds, CancellationToken ct);

    Task<IReadOnlyList<Verbundnachricht>> VerbundnachrichtenAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Verbund verbund);

    void Hinzufuegen(Verbundnachricht nachricht);

    Task SpeichernAsync(CancellationToken ct);
}

/// <summary>Bild eines Review ohne Inhalt.</summary>
public sealed record ReviewbildInfo(Guid Id, string FeldId, string? Beschriftung, int Breite, int Hoehe);

/// <summary>
/// Benachrichtigt offene Apps über SignalR und Geräte über Push (ADR 0007). Fehler beim Versand brechen den
/// Anwendungsfall nie ab.
/// </summary>
public interface IMeldungen
{
    /// <summary>Alle offenen Apps des Mandanten laden den Einsatz neu.</summary>
    Task GeaendertAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Meldung an Konten: immer an offene Apps, als Push nur mit <paramref name="push"/>.</summary>
    Task SendenAsync(IReadOnlyCollection<Guid> konten, MeldungDto meldung, bool push, CancellationToken ct);

    /// <summary>Push ohne Anzeige nur an native Apps (stiller Test, ER-03); keine Meldung an offene Apps.</summary>
    Task StillAsync(IReadOnlyCollection<Guid> konten, MeldungDto meldung, CancellationToken ct);
}

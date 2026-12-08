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

    /// <summary>Löscht Spurpunkte und Zeiträume sofort (AR-05).</summary>
    Task AufzeichnungLoeschenAsync(Guid einsatzId, CancellationToken ct);

    void Hinzufuegen(Einsatz einsatz);

    void Hinzufuegen(Teilnahme teilnahme);

    void Hinzufuegen(Nachricht nachricht);

    void Hinzufuegen(Lesestand lesestand);

    void Hinzufuegen(Rettling rettling);

    void Hinzufuegen(Externe externe);

    void Hinzufuegen(Logeintrag eintrag);

    void Hinzufuegen(Aufzeichnungsabschnitt abschnitt);

    void Hinzufuegen(Spurpunkt punkt);

    Task SpeichernAsync(CancellationToken ct);
}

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

using Swiftwater.Sicherheit.Domain;

namespace Swiftwater.Sicherheit.Application;

/// <summary>Daten der Sicherheit des Mandanten (Datenbank des Mandanten, Schema «sicherheit»).</summary>
public interface ISicherheitsSpeicher
{
    /// <summary>Einstellungen; ohne gespeicherte die Standardwerte (zum Speichern hinzugefügt).</summary>
    Task<Sicherheitseinstellungen> EinstellungenAsync(CancellationToken ct);

    /// <summary>Temperatur und Prüfstand des Einsatzes; fehlt er, wird er angelegt.</summary>
    Task<Einsatzsicherheit> EinsatzAsync(Guid einsatzId, CancellationToken ct);

    Task<IReadOnlyList<Notruf>> NotrufeAsync(Guid einsatzId, bool nurLaufende, CancellationToken ct);

    Task<IReadOnlyList<Wasserzeit>> WasserzeitenAsync(Guid einsatzId, bool nurLaufende, CancellationToken ct);

    /// <summary>Abgeschlossene Wasserzeiten mehrerer Einsätze, optional nur einer Person (WZT-08).</summary>
    Task<IReadOnlyList<Wasserzeit>> WasserzeitenAsync(IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct);

    Task<IReadOnlyList<Totmannmeldung>> TotmannAsync(Guid einsatzId, bool nurOffene, CancellationToken ct);

    Task<IReadOnlyList<Einsatzkraftzustand>> ZustaendeAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Zustand der Person im Einsatz; fehlt er, wird er angelegt.</summary>
    Task<Einsatzkraftzustand> ZustandAsync(Guid einsatzId, Guid kontoId, CancellationToken ct);

    Task<Kaelteschutzvorgabe?> KaelteschutzAsync(Guid kontoId, CancellationToken ct);

    void Hinzufuegen(Notruf notruf);

    void Hinzufuegen(Wasserzeit wasserzeit);

    void Hinzufuegen(Totmannmeldung meldung);

    void Hinzufuegen(Kaelteschutzvorgabe vorgabe);

    /// <summary>Konto gelöscht: alle Daten der Person entfernen.</summary>
    Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct);

    Task SpeichernAsync(CancellationToken ct);
}

namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Einsatzdaten für andere Module, z. B. beim Deaktivieren und Löschen von Personen (BE-06, BE-07).</summary>
public interface IEinsatzVerzeichnis
{
    /// <summary>Kommt das Konto im laufenden Mandanten in Einsatzdaten vor (Teilnahme, Start, Nachricht, Log)?</summary>
    Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct);

    /// <summary>Trägt das Konto aus laufenden Einsätzen des Mandanten aus (BE-06).</summary>
    Task AustragenAsync(Guid kontoId, CancellationToken ct);
}

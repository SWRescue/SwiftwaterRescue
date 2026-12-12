namespace Swiftwater.SharedKernel;

/// <summary>Stufe eines Eintrags im Applikationslog (VW-06).</summary>
public enum Logstufe
{
    Info = 1,
    Warnung = 2,
    Fehler = 3,
}

/// <summary>
/// Technisches Applikationslog der Organisation des laufenden Mandanten (VW-06). Nie Passwörter, Schlüssel,
/// Standorte oder Einsatzinhalte schreiben. Ohne gesetzten Mandanten geht der Eintrag nur ins Server-Log.
/// </summary>
public interface IApplikationslog
{
    Task SchreibenAsync(Logstufe stufe, string bereich, string text, Guid? kontoId, CancellationToken ct);
}

/// <summary>
/// Benachrichtigung, dass eine Person aus einer Organisation gelöscht wurde (BE-07, BE-13): Module entfernen
/// ihre Daten im Mandanten der Anfrage; wurde auch das Konto gelöscht, zusätzlich alle Daten zum Konto.
/// </summary>
public interface IPersonEntfernt
{
    Task EntferntAsync(Guid kontoId, bool kontoGeloescht, CancellationToken ct);
}

/// <summary>
/// Frage an die Module, ob eine Person in Einsatz- oder Übungsdaten der Organisation der Anfrage vorkommt (BE-07).
/// Solche Personen lassen sich nur mit dem Recht «Endgültig löschen» löschen, sonst nur deaktivieren.
/// </summary>
public interface IPersonVerwendet
{
    Task<bool> KommtVorAsync(Guid kontoId, CancellationToken ct);
}

/// <summary>
/// Benachrichtigung, dass eine Person in der Organisation der Anfrage deaktiviert wurde (BE-06): Module beenden
/// laufende Beteiligungen, z. B. die Teilnahme an Einsätzen; die Daten bleiben.
/// </summary>
public interface IPersonDeaktiviert
{
    Task DeaktiviertAsync(Guid kontoId, CancellationToken ct);
}

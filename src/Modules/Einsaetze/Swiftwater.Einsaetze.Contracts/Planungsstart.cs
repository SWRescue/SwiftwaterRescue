using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Start einer vorbereiteten Planung (Übung) durch das Modul Planungen (UE-01, UE-04, UE-05).</summary>
public interface IPlanungsstart
{
    /// <summary>
    /// Startet einen Einsatz des Typs mit dem Aufgebot der Planung und alarmiert nur die Aufgebotenen ohne die
    /// Übungsleitung. Die Übungsleitung hat ohne Teilnahme die Rechte der Einsatzleitung.
    /// </summary>
    Task<Result<Guid>> StartenAsync(Planungsstart start, CancellationToken ct);
}

/// <summary>Daten eines Starts aus einer Planung.</summary>
/// <param name="Akteur">Startende Person (gehört zur Übungsleitung).</param>
/// <param name="PlanungId">Planung.</param>
/// <param name="Titel">Titel der Planung, für das Log.</param>
/// <param name="EinsatztypId">Einsatztyp (mit «Planungen erlaubt»).</param>
/// <param name="Meldung">Aufgebotsmeldung.</param>
/// <param name="Gruppen">Aufgebotene Einsatzgruppen.</param>
/// <param name="Personen">Aufgebotene Einzelpersonen.</param>
/// <param name="Alle">Alle beim Typ aufbietbaren Gruppen.</param>
/// <param name="Uebungsleitung">Personen der Übungsleitung.</param>
public sealed record Planungsstart(
    Guid Akteur,
    Guid PlanungId,
    string Titel,
    Guid EinsatztypId,
    string Meldung,
    IReadOnlyList<Guid> Gruppen,
    IReadOnlyList<Guid> Personen,
    bool Alle,
    IReadOnlyList<Guid> Uebungsleitung);

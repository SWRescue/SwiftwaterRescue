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

    /// <summary>
    /// Was eine gemeinsame Übung des Typs bei den Partnerorganisationen aufbieten kann, mit deren aktiven Personen für
    /// die Übungsleitung (PO-10). Die Rechte prüft das Modul Planungen.
    /// </summary>
    Task<IReadOnlyList<PartnerAufgebotDto>> PartnerAsync(Guid einsatztypId, CancellationToken ct);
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
/// <param name="Partner">Gemeinsame Übung: Gruppen und Übungsleitung bei Partnern (PO-10).</param>
public sealed record Planungsstart(
    Guid Akteur,
    Guid PlanungId,
    string Titel,
    Guid EinsatztypId,
    string Meldung,
    IReadOnlyList<Guid> Gruppen,
    IReadOnlyList<Guid> Personen,
    bool Alle,
    IReadOnlyList<Guid> Uebungsleitung,
    IReadOnlyList<PartnerAuswahl>? Partner = null);

/// <summary>
/// Vorbereitete Abläufe im laufenden Einsatz ausführen: freigegebene Übungselemente (UE-02, UE-03) und geladene
/// Einsatzkonzepte (KZ-05 bis KZ-09). Die Rechte prüfen die Module Planungen bzw. Konzepte; <c>akteur</c> leer =
/// automatisch, im Log «System».
/// </summary>
public interface IUebungsablauf
{
    /// <summary>Neuer Rettling (ohne Namen «Unbekannter Rettling» mit Nummer).</summary>
    Task<Result<UebungsrettlingDto>> RettlingAsync(Guid einsatzId, Guid? akteur, string? name, string? beschreibung, CancellationToken ct);

    /// <summary>Nummer eines vorhandenen Rettlings oder leer, wenn es ihn nicht mehr gibt.</summary>
    Task<UebungsrettlingDto?> RettlingSuchenAsync(Guid einsatzId, Guid rettlingId, CancellationToken ct);

    /// <summary>Neue externe Einsatzkraft (Funktion «Externe Einsatzkräfte», optional aus einer Vorlage).</summary>
    Task<Result<Guid>> ExterneAsync(Guid einsatzId, Guid? akteur, ExterneAnfrage daten, CancellationToken ct);

    /// <summary>Externe Einsatzkraft entfernen; gibt es sie nicht mehr, ist nichts zu tun.</summary>
    Task<Result> ExterneEntfernenAsync(Guid einsatzId, Guid? akteur, Guid externeId, CancellationToken ct);

    /// <summary>Nachricht der Person an alle Teilnehmenden (ohne Funktion «Nachrichten» entfällt sie).</summary>
    Task NachrichtAsync(Guid einsatzId, Guid absender, string text, CancellationToken ct);

    /// <summary>Nachricht an einzelne Teilnehmende, optional mit Standort (Auftrag eines Postens, KZ-07).</summary>
    Task NachrichtAnAsync(Guid einsatzId, Guid absender, string text, IReadOnlyList<Guid> empfaenger, double? breite, double? laenge, CancellationToken ct);

    /// <summary>Spezialrolle einer teilnehmenden Person setzen (Posten mit «Spezialrolle setzen», KZ-07).</summary>
    Task<Result> RolleSetzenAsync(Guid einsatzId, Guid? akteur, Guid kontoId, Guid spezialrolleId, CancellationToken ct);

    /// <summary>Einsatzgruppen nachbieten; nur durch eine Person der Einsatzleitung mit deren Rechten (KZ-07).</summary>
    Task<Result> NachbietenAsync(Guid akteur, Guid einsatzId, IReadOnlyList<Guid> gruppen, CancellationToken ct);

    /// <summary>Aktive externe Einsatzkräfte des Einsatzes («Aus Einsatz übernehmen», KZ-10).</summary>
    Task<IReadOnlyList<ExterneStandDto>> ExterneListeAsync(Guid einsatzId, CancellationToken ct);
}

/// <summary>Externe Einsatzkraft eines Einsatzes.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Daten">Angaben.</param>
public sealed record ExterneStandDto(Guid Id, ExterneAnfrage Daten);

/// <summary>Ein Rettling, den ein Übungselement angelegt hat.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Nummer">Fortlaufende Nummer.</param>
public sealed record UebungsrettlingDto(Guid Id, int Nummer);

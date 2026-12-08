using Swiftwater.SharedKernel;

namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Start eines Einsatzes ohne Person, z. B. durch eine E-Mail (EM-04).</summary>
public interface ISystemstart
{
    /// <summary>Laufender Einsatz dieses Einsatztyps oder leer (EM-06).</summary>
    Task<Guid?> LaufenderEinsatzAsync(Guid einsatztypId, CancellationToken ct);

    /// <summary>Startet und alarmiert; im Log steht «System» mit der Quelle.</summary>
    Task<Result<Guid>> StartenAsync(Systemstart start, CancellationToken ct);

    /// <summary>Einsatz ohne Prüfung der Sichtbarkeit (für Abläufe ohne Person, z. B. Gastlinks).</summary>
    Task<SystemEinsatzDto?> EinsatzAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Aktive Einsatzkräfte ohne Prüfung der Sichtbarkeit.</summary>
    Task<IReadOnlyList<EinsatzkraftStandDto>> EinsatzkraefteAsync(Guid einsatzId, CancellationToken ct);
}

/// <summary>Ein Einsatz für Abläufe ohne Person.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Typname">Name des Einsatztyps.</param>
/// <param name="Laeuft">Noch nicht beendet.</param>
/// <param name="Alarmzeit">Alarmeingang.</param>
/// <param name="Funktionen">Beim Einsatztyp eingeschaltete Funktionen.</param>
public sealed record SystemEinsatzDto(Guid Id, Guid EinsatztypId, string Typname, bool Laeuft, DateTimeOffset Alarmzeit, IReadOnlyList<string> Funktionen);

/// <summary>Daten eines Starts ohne Person.</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarmeingang (Datum der E-Mail) oder leer = jetzt.</param>
/// <param name="Gruppen">Aufgebotene Gruppen; leer = alle beim Typ aufbietbaren.</param>
/// <param name="Quelle">Wer ausgelöst hat (Absender), für das Log.</param>
public sealed record Systemstart(Guid EinsatztypId, string Meldung, DateTimeOffset? Alarmzeit, IReadOnlyList<Guid> Gruppen, string Quelle);

/// <summary>Probealarm und stille Tests an die Geräte (ER-03, ER-05).</summary>
public interface IGeraeteversand
{
    /// <summary>Läuft ein Primäreinsatz (dann entfällt der Probealarm)?</summary>
    Task<bool> ScharfLaeuftAsync(CancellationToken ct);

    /// <summary>
    /// Sichtbarer Testalarm an die aktiven Mitglieder der Gruppen (leer = alle aktiven), ohne Abwesende.
    /// Gibt die Zahl der Empfänger zurück.
    /// </summary>
    Task<int> ProbealarmAsync(IReadOnlyList<Guid> gruppen, string stufe, CancellationToken ct);

    /// <summary>Push ohne Anzeige an die nativen Apps der Konten; die App quittiert mit der Kennung.</summary>
    Task StillerTestAsync(IReadOnlyCollection<Guid> konten, Guid kennung, CancellationToken ct);

    /// <summary>Aktive Mitglieder mit Name und Gruppen, für die Übersicht der Erreichbarkeit.</summary>
    Task<IReadOnlyList<PersonGruppenDto>> PersonenAsync(CancellationToken ct);

    /// <summary>Leise Meldung ohne Einsatz an die Geräte der Konten (z. B. Erinnerung an eine Lesebestätigung).</summary>
    Task HinweisAsync(IReadOnlyCollection<Guid> konten, string art, string titel, string text, CancellationToken ct);
}

/// <summary>Aktives Mitglied mit seinen Einsatzgruppen.</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Gruppen">Einsatzgruppen.</param>
public sealed record PersonGruppenDto(Guid KontoId, string Name, IReadOnlyList<Guid> Gruppen);

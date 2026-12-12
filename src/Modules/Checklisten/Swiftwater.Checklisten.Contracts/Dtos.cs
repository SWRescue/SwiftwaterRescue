namespace Swiftwater.Checklisten.Contracts;

/// <summary>Ein Punkt einer Vorlage (CL-01).</summary>
/// <param name="Id">Kurze Kennung; leer = neu.</param>
/// <param name="Text">Bezeichnung.</param>
/// <param name="Art">haken, zahl oder text.</param>
public sealed record ChecklistenpunktDto(string? Id, string Text, string Art);

/// <summary>Vorlage einer Checkliste in der Verwaltung (CL-01 bis CL-03).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung oder leer.</param>
/// <param name="Punkte">Punkte in Reihenfolge.</param>
/// <param name="Einsatztypen">Einsatztypen; leer = alle.</param>
/// <param name="Ziel">alle, rollen oder fahrzeuge.</param>
/// <param name="Rollen">Spezialrollen bei «rollen».</param>
/// <param name="Zeitpunkt">annehmen, abfahrt, ende oder periodisch.</param>
/// <param name="Reihenfolge">Position in der Liste.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Ausgefuellt">Anzahl ausgefüllter Listen (dann wird beim Löschen nur deaktiviert).</param>
/// <param name="Fahrzeugarten">Fahrzeugarten bei «fahrzeuge».</param>
/// <param name="IntervallTage">Bei «periodisch»: alle n Tage.</param>
/// <param name="Gruppen">Bei «periodisch»: zuständige Einsatzgruppen; leer = alle mit dem Recht.</param>
public sealed record ChecklisteDto(
    Guid Id,
    string Name,
    string? Beschreibung,
    IReadOnlyList<ChecklistenpunktDto> Punkte,
    IReadOnlyList<Guid> Einsatztypen,
    string Ziel,
    IReadOnlyList<Guid> Rollen,
    string Zeitpunkt,
    int Reihenfolge,
    bool Aktiv,
    int Ausgefuellt,
    IReadOnlyList<Guid> Fahrzeugarten,
    int? IntervallTage,
    IReadOnlyList<Guid> Gruppen);

/// <summary>Vorlage anlegen oder ändern.</summary>
/// <param name="Name">Name (1 bis 80 Zeichen).</param>
/// <param name="Beschreibung">Beschreibung (höchstens 500 Zeichen).</param>
/// <param name="Punkte">1 bis 100 Punkte.</param>
/// <param name="Einsatztypen">Einsatztypen; leer = alle.</param>
/// <param name="Ziel">alle, rollen oder fahrzeuge.</param>
/// <param name="Rollen">Spezialrollen bei «rollen».</param>
/// <param name="Zeitpunkt">annehmen, abfahrt, ende oder periodisch (nur bei «fahrzeuge»).</param>
/// <param name="Aktiv">Aktiv; leer = ja.</param>
/// <param name="Fahrzeugarten">Fahrzeugarten bei «fahrzeuge».</param>
/// <param name="IntervallTage">Bei «periodisch»: alle 1 bis 365 Tage.</param>
/// <param name="Gruppen">Bei «periodisch»: zuständige Einsatzgruppen; leer = alle mit dem Recht.</param>
public sealed record ChecklisteAnfrage(
    string Name,
    string? Beschreibung,
    IReadOnlyList<ChecklistenpunktDto> Punkte,
    IReadOnlyList<Guid>? Einsatztypen,
    string Ziel,
    IReadOnlyList<Guid>? Rollen,
    string Zeitpunkt,
    bool? Aktiv,
    IReadOnlyList<Guid>? Fahrzeugarten = null,
    int? IntervallTage = null,
    IReadOnlyList<Guid>? Gruppen = null);

/// <summary>Neue Reihenfolge der Vorlagen.</summary>
/// <param name="Ids">Alle Vorlagen in der gewünschten Reihenfolge.</param>
public sealed record ChecklistenReihenfolgeAnfrage(IReadOnlyList<Guid> Ids);

/// <summary>Gemeldeter Mangel zu einem Punkt (CL-05).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="PunktId">Punkt.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="Einsatzrelevant">Für den Einsatz relevant.</param>
/// <param name="Von">Meldende Person.</param>
/// <param name="Gemeldet">Zeitpunkt.</param>
/// <param name="Zurueckziehbar">Die handelnde Person kann ihn zurückziehen (eigener Mangel, Liste offen).</param>
public sealed record ChecklistenmangelDto(Guid Id, string PunktId, string Bemerkung, bool Einsatzrelevant, string Von, DateTimeOffset Gemeldet, bool Zurueckziehbar);

/// <summary>Ein Punkt einer Liste mit Wert und Mängeln.</summary>
/// <param name="Id">Punkt.</param>
/// <param name="Text">Bezeichnung.</param>
/// <param name="Art">haken, zahl oder text.</param>
/// <param name="Wert">Wert oder leer.</param>
/// <param name="Zeit">Letzte Änderung oder leer.</param>
/// <param name="Maengel">Gemeldete Mängel.</param>
public sealed record LaufpunktDto(string Id, string Text, string Art, string? Wert, DateTimeOffset? Zeit, IReadOnlyList<ChecklistenmangelDto> Maengel);

/// <summary>Eine Checkliste der Person in einem Einsatz (CL-04).</summary>
/// <param name="ChecklisteId">Vorlage.</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung der Vorlage oder leer.</param>
/// <param name="Zeitpunkt">annehmen, abfahrt oder ende.</param>
/// <param name="Punkte">Punkte mit Werten.</param>
/// <param name="Begonnen">Mindestens ein Wert oder Mangel ist gespeichert.</param>
/// <param name="Erledigt">Abgeschlossen am oder leer.</param>
/// <param name="ErledigtVon">Wer abgeschlossen hat.</param>
/// <param name="FahrzeugId">Fahrzeug bei Fahrzeuglisten (CL-02), sonst leer.</param>
/// <param name="Fahrzeug">Name des Fahrzeugs oder leer.</param>
public sealed record ChecklistenlaufDto(
    Guid ChecklisteId,
    string Name,
    string? Beschreibung,
    string Zeitpunkt,
    IReadOnlyList<LaufpunktDto> Punkte,
    bool Begonnen,
    DateTimeOffset? Erledigt,
    string? ErledigtVon,
    Guid? FahrzeugId = null,
    string? Fahrzeug = null);

/// <summary>Checklisten der Person und des eigenen Fahrzeugs in einem Einsatz (CL-04).</summary>
/// <param name="Listen">Eigene Listen und Listen des eigenen Fahrzeugs in der Reihenfolge der Verwaltung.</param>
/// <param name="Weitere">Listen weiterer Fahrzeuge passender Art (auf Wunsch angezeigt).</param>
public sealed record EinsatzChecklistenDto(IReadOnlyList<ChecklistenlaufDto> Listen, IReadOnlyList<ChecklistenlaufDto> Weitere);

/// <summary>Wert eines Punkts setzen; leer = zurücksetzen.</summary>
/// <param name="Wert">«1» bzw. leer bei Häkchen, Zahl oder Text.</param>
public sealed record PunktwertAnfrage(string? Wert);

/// <summary>Mangel melden (CL-05).</summary>
/// <param name="PunktId">Punkt.</param>
/// <param name="Bemerkung">Bemerkung (1 bis 500 Zeichen).</param>
/// <param name="Einsatzrelevant">Für den Einsatz relevant.</param>
public sealed record MangelAnfrage(string PunktId, string Bemerkung, bool Einsatzrelevant);

/// <summary>Liste abschliessen oder wieder öffnen.</summary>
/// <param name="Erledigt">true = erledigt, false = wieder öffnen.</param>
public sealed record ChecklisteErledigtAnfrage(bool Erledigt);

/// <summary>Offene Liste «nach Einsatzende» (CL-06).</summary>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Meldung">Alarmmeldung.</param>
/// <param name="Beendet">Ende des Einsatzes.</param>
/// <param name="Liste">Die Liste.</param>
public sealed record OffeneChecklisteDto(Guid EinsatzId, string Typname, string Meldung, DateTimeOffset Beendet, ChecklistenlaufDto Liste);

/// <summary>Fällige periodische Kontrolle eines Fahrzeugs (CL-07).</summary>
/// <param name="Faellig">Fällig seit; leer = noch nie erledigt.</param>
/// <param name="LetzteErledigt">Letzte erledigte Kontrolle oder leer.</param>
/// <param name="Liste">Die Liste mit <see cref="ChecklistenlaufDto.FahrzeugId"/>.</param>
public sealed record FahrzeugkontrolleDto(DateTimeOffset? Faellig, DateTimeOffset? LetzteErledigt, ChecklistenlaufDto Liste);

/// <summary>Offene Listen der Person ausserhalb von Einsätzen.</summary>
/// <param name="Listen">Listen nach dem Einsatzende, neueste zuerst.</param>
/// <param name="Kontrollen">Fällige periodische Fahrzeugkontrollen, für die die Person zuständig ist (CL-07).</param>
public sealed record MeineChecklistenDto(IReadOnlyList<OffeneChecklisteDto> Listen, IReadOnlyList<FahrzeugkontrolleDto> Kontrollen);

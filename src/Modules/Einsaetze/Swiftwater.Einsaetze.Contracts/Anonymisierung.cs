namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Eigene Frist einer Stufe für einen Einsatztyp (LO-07, LO-10).</summary>
/// <param name="TypId">Einsatztyp.</param>
/// <param name="Einsatz">Tage nach dem Ende bei Einsätzen; leer = nie automatisch.</param>
/// <param name="Uebung">Tage nach dem Ende bei Übungen; leer = nie automatisch.</param>
public sealed record TypfristDto(Guid TypId, int? Einsatz, int? Uebung);

/// <summary>Eine Stufe der Anonymisierung mit ihrer Einstellung.</summary>
/// <param name="Stufe">anzeige, sprache, replay, protokoll, freitexte, teilnahmen, fotos oder aufzeichnung.</param>
/// <param name="Endgueltig">Nicht umkehrbar (alle ausser «anzeige»).</param>
/// <param name="Angeboten">Von Hand und automatisch anwendbar.</param>
/// <param name="VorgabeEinsatz">Vorgegebene Frist bei Einsätzen in Tagen (LO-10).</param>
/// <param name="VorgabeUebung">Vorgegebene Frist bei Übungen in Tagen (LO-10).</param>
/// <param name="Fristen">Eigene Fristen je Einsatztyp; fehlt ein Typ, gilt die Vorgabe.</param>
public sealed record AnonymisierungsstufeDto(string Stufe, bool Endgueltig, bool Angeboten, int VorgabeEinsatz, int VorgabeUebung, IReadOnlyList<TypfristDto> Fristen);

/// <summary>Einsatztyp in der Einstellung der Anonymisierung.</summary>
/// <param name="Id">Einsatztyp.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Sicherung">Einsätze vor dem Anonymisieren sichern (LO-23).</param>
public sealed record AnonymisierungstypDto(Guid Id, string Name, string Farbe, bool Aktiv, bool Sicherung);

/// <summary>Einstellung der Anonymisierung (Verwaltung «Anonymisierung»).</summary>
/// <param name="Stufen">Stufen in ihrer Reihenfolge.</param>
/// <param name="Typen">Einsatztypen.</param>
public sealed record AnonymisierungDto(IReadOnlyList<AnonymisierungsstufeDto> Stufen, IReadOnlyList<AnonymisierungstypDto> Typen);

/// <summary>Einstellung einer Stufe speichern.</summary>
/// <param name="Stufe">Stufe.</param>
/// <param name="Angeboten">Angeboten.</param>
/// <param name="Fristen">Eigene Fristen je Einsatztyp; fehlende Typen nutzen die Vorgabe.</param>
public sealed record AnonymisierungsstufeSpeichernDto(string Stufe, bool Angeboten, IReadOnlyList<TypfristDto> Fristen);

/// <summary>Einstellung der Anonymisierung speichern.</summary>
/// <param name="Stufen">Stufen.</param>
/// <param name="OhneSicherung">Einsatztypen ohne Sicherung vor dem Anonymisieren.</param>
public sealed record AnonymisierungSpeichernDto(IReadOnlyList<AnonymisierungsstufeSpeichernDto> Stufen, IReadOnlyList<Guid> OhneSicherung);

/// <summary>Beendeter Einsatz mit dem Stand der Anonymisierung (LO-07, LO-08).</summary>
/// <param name="Id">Einsatz.</param>
/// <param name="Typname">Name des Einsatztyps.</param>
/// <param name="Typfarbe">Farbe des Einsatztyps.</param>
/// <param name="Meldung">Alarmmeldung.</param>
/// <param name="Alarmzeit">Alarmzeit.</param>
/// <param name="Beendet">Ende.</param>
/// <param name="Uebung">Übung.</param>
/// <param name="Erledigt">Erledigte Stufen.</param>
/// <param name="Offen">Stufen, die sich noch anwenden lassen (ohne Aufzeichnung fehlen Replay und Aufzeichnung).</param>
public sealed record AnonymisierbarerEinsatzDto(
    Guid Id, string Typname, string Typfarbe, string Meldung, DateTimeOffset Alarmzeit, DateTimeOffset Beendet, bool Uebung,
    IReadOnlyList<string> Erledigt, IReadOnlyList<string> Offen);

/// <summary>Stufen auf Einsätze anwenden (LO-07, LO-08).</summary>
/// <param name="Einsaetze">Beendete Einsätze, höchstens 1000.</param>
/// <param name="Stufen">Stufen; je Einsatz in ihrer Reihenfolge, Erledigtes wird übersprungen.</param>
public sealed record AnonymisierenDto(IReadOnlyList<Guid> Einsaetze, IReadOnlyList<string> Stufen);

/// <summary>Anonymisierte Anzeige aufheben (LO-08).</summary>
/// <param name="Einsaetze">Einsätze, höchstens 1000.</param>
public sealed record AnzeigeAufhebenDto(IReadOnlyList<Guid> Einsaetze);

/// <summary>Fehler bei einem Einsatz.</summary>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="Code">Fehlercode, z. B. anonymisierung.sicherung.</param>
public sealed record AnonymisierungsfehlerDto(Guid EinsatzId, string Code);

/// <summary>Ergebnis der Anonymisierung.</summary>
/// <param name="Angewendet">Anzahl angewendeter Stufen.</param>
/// <param name="Fehler">Einsätze mit Fehler; sie bleiben unverändert in der fehlgeschlagenen Stufe.</param>
public sealed record AnonymisierungsergebnisDto(int Angewendet, IReadOnlyList<AnonymisierungsfehlerDto> Fehler);

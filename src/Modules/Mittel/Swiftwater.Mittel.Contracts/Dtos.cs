namespace Swiftwater.Mittel.Contracts;

/// <summary>Punkt der Spur eines Luftfahrzeugs.</summary>
public sealed record SpurpunktDto(double Breite, double Laenge, double? HoeheM, DateTimeOffset Zeit);

/// <summary>Ein Luftfahrzeug auf der Karte (HE-01); Einheiten SI.</summary>
/// <param name="Hex">ICAO-Adresse.</param>
/// <param name="Rufzeichen">Callsign.</param>
/// <param name="Kennzeichen">Registrierung.</param>
/// <param name="Typ">ICAO-Typ.</param>
/// <param name="Beschreibung">Typbezeichnung.</param>
/// <param name="Rettung">Name aus der Liste der Rettungshelikopter oder leer.</param>
/// <param name="Helikopter">Drehflügler (Kategorie A7) oder Rettungshelikopter.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="HoeheM">Höhe in Metern.</param>
/// <param name="AmBoden">Am Boden.</param>
/// <param name="GeschwindigkeitMs">Geschwindigkeit über Grund in m/s.</param>
/// <param name="Kurs">Kurs in Grad.</param>
/// <param name="SteigrateMs">Steig- oder Sinkrate in m/s.</param>
/// <param name="Gesehen">Zeit der Position.</param>
/// <param name="Spur">Spur der letzten Minuten, älteste zuerst.</param>
public sealed record LuftfahrzeugDto(
    string Hex,
    string? Rufzeichen,
    string? Kennzeichen,
    string? Typ,
    string? Beschreibung,
    string? Rettung,
    bool Helikopter,
    double Breite,
    double Laenge,
    double? HoeheM,
    bool AmBoden,
    double? GeschwindigkeitMs,
    double? Kurs,
    double? SteigrateMs,
    DateTimeOffset Gesehen,
    IReadOnlyList<SpurpunktDto> Spur);

/// <summary>Helikopter im Einsatz bzw. in der Umgebung.</summary>
/// <param name="An">Anzeige eingeschaltet (Hauptschalter und Schalter des Einsatzes).</param>
/// <param name="Sichtbar">Die Person darf sie sehen.</param>
/// <param name="Schaltbar">Die Person darf im Einsatz ein- und ausschalten.</param>
/// <param name="IntervallS">Abfrageintervall der App.</param>
/// <param name="Luftfahrzeuge">Gefilterte Luftfahrzeuge in der Relevanzzone.</param>
/// <param name="Abgerufen">Letzte erfolgreiche Abfrage der Quellen.</param>
/// <param name="Erreichbar">Mindestens eine Quelle hat geantwortet.</param>
public sealed record HelikopterDto(
    bool An,
    bool Sichtbar,
    bool Schaltbar,
    int IntervallS,
    IReadOnlyList<LuftfahrzeugDto> Luftfahrzeuge,
    DateTimeOffset? Abgerufen,
    bool Erreichbar);

public sealed record HelikopterSchaltenAnfrage(bool An);

public sealed record RettungskennungDto(string Kennung, string Name);

/// <summary>Einstellungen der Helikopter-Anzeige (HE-02, HE-03, HE-05).</summary>
public sealed record HelikoptereinstellungenDto(
    bool An,
    IReadOnlyList<string> Quellen,
    string Filter,
    string Sichtbarkeit,
    bool Oeffentlich,
    bool Replay,
    int UmkreisKm,
    int MaxHoeheM,
    int MaxAlterS,
    int SpurMin,
    int IntervallS,
    int HeimKm,
    IReadOnlyList<RettungskennungDto> Rettungsliste,
    IReadOnlyList<Guid> EinsatztypenAus,
    IReadOnlyList<string> BekannteQuellen);

/// <summary>Stand einer ADS-B-Quelle für die Verwaltung.</summary>
public sealed record AdsbQuellenstandDto(string Quelle, DateTimeOffset? Versucht, DateTimeOffset? Erfolgreich, int Luftfahrzeuge, int? Millisekunden, string? Fehler);

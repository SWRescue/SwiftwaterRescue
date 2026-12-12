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

/// <summary>Höchstzahl je aufgenommener Fahrzeugart; leer = unbegrenzt (FZ-02).</summary>
public sealed record AufnahmeDto(Guid ArtId, int? Max);

/// <summary>Fahrzeugart (FZ-02).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Symbol">Einsatzsymbol oder leer.</param>
/// <param name="Reihenfolge">Reihenfolge.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="NimmtPersonen">Nimmt Personen auf.</param>
/// <param name="Wasserfahrzeug">Wasserfahrzeug.</param>
/// <param name="Aufnahmen">Arten, die sie aufnimmt bzw. zieht.</param>
/// <param name="GesamtMax">Höchstzahl über alle Arten oder leer.</param>
public sealed record FahrzeugartDto(Guid Id, string Name, string? Symbol, int Reihenfolge, bool Aktiv, bool NimmtPersonen, bool Wasserfahrzeug, IReadOnlyList<AufnahmeDto> Aufnahmen, int? GesamtMax);

/// <summary>Fahrzeugart anlegen oder ändern.</summary>
public sealed record FahrzeugartAnfrage(string? Name, string? Symbol, int Reihenfolge, bool Aktiv, bool NimmtPersonen, bool Wasserfahrzeug, IReadOnlyList<AufnahmeDto>? Aufnahmen, int? GesamtMax);

/// <summary>Fahrzeug in der Verwaltung (FZ-03, FZ-15, CL-09).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="ArtId">Fahrzeugart.</param>
/// <param name="Kuerzel">Kürzel im Marker.</param>
/// <param name="Farbe">Farbe #rrggbb.</param>
/// <param name="Uuid">iBeacon-UUID oder leer = Standard-UUID.</param>
/// <param name="Major">Major.</param>
/// <param name="Minor">Minor.</param>
/// <param name="Mac">MAC-Adresse des Beacons (FZ-15).</param>
/// <param name="Reihenfolge">Reihenfolge.</param>
/// <param name="GesamtMax">Übersteuert die Gesamtzahl der Art.</param>
/// <param name="Breite">Letzter Standort.</param>
/// <param name="Laenge">Letzter Standort.</param>
/// <param name="Gesehen">Zeit der letzten Sichtung.</param>
/// <param name="BatterieProzent">Batteriestand des Beacons.</param>
/// <param name="TraegerId">Träger im Verbund.</param>
/// <param name="NichtEinsatzbereit">Grund, wenn nicht einsatzbereit.</param>
/// <param name="OffeneMaengel">Anzahl offener Mängel.</param>
public sealed record FahrzeugDto(
    Guid Id,
    string Name,
    string? Beschreibung,
    Guid ArtId,
    string? Kuerzel,
    string Farbe,
    string? Uuid,
    int? Major,
    int? Minor,
    string? Mac,
    int Reihenfolge,
    int? GesamtMax,
    double? Breite,
    double? Laenge,
    DateTimeOffset? Gesehen,
    int? BatterieProzent,
    Guid? TraegerId,
    string? NichtEinsatzbereit,
    int OffeneMaengel);

/// <summary>Fahrzeug anlegen oder ändern.</summary>
public sealed record FahrzeugAnfrage(string? Name, string? Beschreibung, Guid ArtId, string? Kuerzel, string? Farbe, string? Uuid, int? Major, int? Minor, string? Mac, int Reihenfolge, int? GesamtMax);

/// <summary>Beacon zuordnen («Beacon einlernen», FZ-12).</summary>
public sealed record FahrzeugBeaconAnfrage(string? Uuid, int Major, int Minor, string? Mac);

/// <summary>Standort von Hand setzen.</summary>
public sealed record FahrzeugStandortAnfrage(double Breite, double Laenge);

/// <summary>«Nicht einsatzbereit» setzen (Grund) oder aufheben (leer, CL-09).</summary>
public sealed record FahrzeugBereitschaftAnfrage(string? Grund);

/// <summary>Verladen bzw. anhängen (Träger) oder abladen (leer, FZ-08).</summary>
public sealed record FahrzeugTraegerAnfrage(Guid? TraegerId);

/// <summary>Einstellungen der Fahrzeuge (FZ-04 bis FZ-09).</summary>
public sealed record FahrzeugeinstellungenDto(
    string StandardUuid,
    IReadOnlyList<string> WeitereUuids,
    string SichtEinsatz,
    string SichtOhneEinsatz,
    bool Oeffentlich,
    int BlassMin,
    int AbstandEinsatzS,
    bool AusserhalbErlaubt,
    int AbstandAusserhalbMin,
    bool Automatik,
    bool PersonenImFahrzeug,
    int InsassenRssi);

/// <summary>Fahrzeuge, Arten und Einstellungen für die Verwaltung.</summary>
public sealed record FahrzeugverwaltungDto(IReadOnlyList<FahrzeugartDto> Arten, IReadOnlyList<FahrzeugDto> Fahrzeuge, FahrzeugeinstellungenDto Einstellungen);

/// <summary>Mangel an einem Fahrzeug (CL-08).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="FahrzeugId">Fahrzeug.</param>
/// <param name="Text">Beschreibung.</param>
/// <param name="Einsatzrelevant">Erscheint im Einsatz beim Fahrzeug.</param>
/// <param name="Erfasst">Erfasst am.</param>
/// <param name="ErfasstVon">Erfasst von (Name) oder leer.</param>
/// <param name="Behoben">Behoben am oder leer.</param>
/// <param name="BehobenVon">Behoben von (Name) oder leer.</param>
/// <param name="Bemerkung">Bemerkung zur Behebung.</param>
public sealed record MangelDto(Guid Id, Guid FahrzeugId, string Text, bool Einsatzrelevant, DateTimeOffset Erfasst, string? ErfasstVon, DateTimeOffset? Behoben, string? BehobenVon, string? Bemerkung);

/// <summary>Fahrzeug in der Mängelliste.</summary>
public sealed record MangelfahrzeugDto(Guid Id, string Name, string? Kuerzel, string Farbe, string? NichtEinsatzbereit);

/// <summary>Mängelliste: offene und in den letzten 90 Tagen behobene Mängel (CL-08).</summary>
public sealed record MaengellisteDto(IReadOnlyList<MangelfahrzeugDto> Fahrzeuge, IReadOnlyList<MangelDto> Maengel);

/// <summary>Fahrzeugart zur Auswahl, z. B. für Fahrzeuglisten der Checklisten (CL-03).</summary>
public sealed record FahrzeugartwahlDto(Guid Id, string Name, bool Aktiv);

/// <summary>Mangel erfassen oder ändern.</summary>
public sealed record FahrzeugmangelAnfrage(Guid FahrzeugId, string? Text, bool Einsatzrelevant);

/// <summary>Mangel als behoben markieren.</summary>
public sealed record MangelBehebenAnfrage(string? Bemerkung);

/// <summary>Ein Fahrzeug auf der Karte (FZ-01, FZ-11).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="ArtId">Art.</param>
/// <param name="Art">Name der Art.</param>
/// <param name="Symbol">Symbol der Art.</param>
/// <param name="Wasserfahrzeug">Wasserfahrzeug.</param>
/// <param name="NimmtPersonen">Nimmt Personen auf.</param>
/// <param name="Breite">Standort der letzten Sichtung (bei aufgenommenen Fahrzeugen der des Trägers).</param>
/// <param name="Laenge">Standort.</param>
/// <param name="GenauigkeitM">Genauigkeit in Metern.</param>
/// <param name="Gesehen">Zeit der letzten Sichtung.</param>
/// <param name="BatterieProzent">Batteriestand des Beacons.</param>
/// <param name="TraegerId">Träger im Verbund.</param>
/// <param name="VonHand">Verbund von Hand gesetzt.</param>
/// <param name="NichtEinsatzbereit">Grund, wenn nicht einsatzbereit (CL-09).</param>
/// <param name="Maengel">Einsatzrelevante offene Mängel (CL-09).</param>
/// <param name="AnBord">Personen im Fahrzeug (FZ-09).</param>
/// <param name="Traeger">Mögliche Träger zum Verladen bzw. Anhängen.</param>
public sealed record FahrzeugLageDto(
    Guid Id,
    string Name,
    string? Kuerzel,
    string Farbe,
    Guid ArtId,
    string Art,
    string? Symbol,
    bool Wasserfahrzeug,
    bool NimmtPersonen,
    double? Breite,
    double? Laenge,
    double? GenauigkeitM,
    DateTimeOffset? Gesehen,
    int? BatterieProzent,
    Guid? TraegerId,
    bool VonHand,
    string? NichtEinsatzbereit,
    IReadOnlyList<string> Maengel,
    IReadOnlyList<Guid> AnBord,
    IReadOnlyList<Guid> Traeger);

/// <summary>Fahrzeuge im Einsatz bzw. ohne Einsatz (FZ-07, FZ-11).</summary>
/// <param name="Sichtbar">Die Person darf sie sehen.</param>
/// <param name="Verbindbar">Die Person darf von Hand verladen und abladen.</param>
/// <param name="BlassMin">Blass nach so vielen Minuten ohne Sichtung.</param>
/// <param name="Fahrzeuge">Fahrzeuge.</param>
public sealed record FahrzeugeDto(bool Sichtbar, bool Verbindbar, int BlassMin, IReadOnlyList<FahrzeugLageDto> Fahrzeuge);

/// <summary>Ein gesehenes Beacon (FZ-04, FZ-15).</summary>
/// <param name="Uuid">iBeacon-UUID.</param>
/// <param name="Major">Major.</param>
/// <param name="Minor">Minor.</param>
/// <param name="Rssi">Signalstärke in dBm.</param>
/// <param name="BatterieProzent">Batteriestand aus «Device Info» bzw. TLM.</param>
public sealed record BeaconsichtungDto(string Uuid, int Major, int Minor, int? Rssi, int? BatterieProzent);

/// <summary>Meldung der nativen App: Beacons an einem Standort; mit Einsatz nur für Teilnehmende, ohne Einsatz ohne Person (FZ-04, FZ-05).</summary>
public sealed record FahrzeugsichtungAnfrage(Guid? EinsatzId, double Breite, double Laenge, double? GenauigkeitM, IReadOnlyList<BeaconsichtungDto> Beacons);

/// <summary>Ergebnis einer Meldung.</summary>
/// <param name="Erkannt">Erkannte Fahrzeuge.</param>
/// <param name="Uebernommen">Fahrzeuge, deren Standort die Meldung gesetzt hat.</param>
/// <param name="ImFahrzeug">Fahrzeug, in dem die Person gilt (FZ-09), oder leer.</param>
/// <param name="Voll">Träger, die voll sind (Hinweis, FZ-08).</param>
public sealed record FahrzeugsichtungErgebnisDto(IReadOnlyList<Guid> Erkannt, IReadOnlyList<Guid> Uebernommen, Guid? ImFahrzeug, IReadOnlyList<Guid> Voll);

/// <summary>Beacon eines Fahrzeugs für die native App.</summary>
public sealed record FahrzeugbeaconDto(Guid Id, string Name, string Uuid, int Major, int Minor, string? Mac);

/// <summary>Was die native App sucht und wie oft sie meldet (FZ-04 bis FZ-06, FZ-12).</summary>
/// <param name="Uuids">Standard-UUID, weitere UUIDs und eigene UUIDs der Fahrzeuge.</param>
/// <param name="AbstandEinsatzS">Kleinster Abstand der Meldungen im Einsatz.</param>
/// <param name="AusserhalbErlaubt">Meldungen ausserhalb von Einsätzen erlaubt.</param>
/// <param name="AbstandAusserhalbMin">Kleinster Abstand ausserhalb von Einsätzen.</param>
/// <param name="InsassenRssi">Signalstärke, ab der eine Person als «im Fahrzeug» gilt.</param>
/// <param name="Fahrzeuge">Fahrzeuge mit Beacon.</param>
public sealed record BeaconkonfigurationDto(IReadOnlyList<string> Uuids, int AbstandEinsatzS, bool AusserhalbErlaubt, int AbstandAusserhalbMin, int InsassenRssi, IReadOnlyList<FahrzeugbeaconDto> Fahrzeuge);

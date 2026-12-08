namespace Swiftwater.Sicherheit.Contracts;

/// <summary>Sicherheit im Einsatz für die Einsatz-App: Notrufe, Wasserzeit, Totmann und Hinweise.</summary>
/// <param name="NotrufAn">Funktion «Notruf (SOS)» beim Einsatztyp eingeschaltet.</param>
/// <param name="Notrufbedienung">Dauer des Drückens, Countdown und Bestätigung (SO-01, SO-06).</param>
/// <param name="Notrufe">Laufende Notrufe (SO-03).</param>
/// <param name="WasserzeitAn">Funktion «Wasserzeit» eingeschaltet.</param>
/// <param name="Kaelteschutze">Angebotene Kälteschutze.</param>
/// <param name="MeinKaelteschutz">Vorgewählter Kälteschutz der handelnden Person (WZT-02).</param>
/// <param name="Temperatur">Geltende Wassertemperatur (WZT-04).</param>
/// <param name="Wasserzeiten">Laufende Wasserzeiten (WZT-05).</param>
/// <param name="Kaelteschutz">Im Einsatz gesetzter Kälteschutz je Person (WZT-10).</param>
/// <param name="TotmannAn">Funktion «Totmann» eingeschaltet.</param>
/// <param name="IchUeberwacht">Die handelnde Person wird überwacht (Hinweis, Bewegungssensor).</param>
/// <param name="Totmann">Offene Meldungen: die eigene Rückfrage, der Einsatzleitung alle.</param>
/// <param name="Hinweise">Aktuelle Warnungen für den Kopf des Menüs.</param>
public sealed record SicherheitsstandDto(
    bool NotrufAn,
    NotrufbedienungDto Notrufbedienung,
    IReadOnlyList<NotrufDto> Notrufe,
    bool WasserzeitAn,
    IReadOnlyList<string> Kaelteschutze,
    string MeinKaelteschutz,
    WassertemperaturDto? Temperatur,
    IReadOnlyList<WasserzeitDto> Wasserzeiten,
    IReadOnlyList<KaelteschutzDto> Kaelteschutz,
    bool TotmannAn,
    bool IchUeberwacht,
    IReadOnlyList<TotmannDto> Totmann,
    IReadOnlyList<HinweisDto> Hinweise);

/// <summary>Bedienung des SOS-Knopfs.</summary>
/// <param name="HaltenS">Dauer des Drückens in Sekunden.</param>
/// <param name="CountdownS">Countdown in Sekunden (0 = ohne).</param>
/// <param name="Bestaetigen">Vor dem Auslösen bestätigen.</param>
public sealed record NotrufbedienungDto(int HaltenS, int CountdownS, bool Bestaetigen);

/// <summary>Ein laufender Notruf.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Auslösende Person.</param>
/// <param name="Name">Name der Person.</param>
/// <param name="Breite">Standort beim Auslösen.</param>
/// <param name="Laenge">Standort beim Auslösen.</param>
/// <param name="Ausgeloest">Zeitpunkt.</param>
/// <param name="Automatisch">Vom Totmann ausgelöst.</param>
/// <param name="QuittiertVon">Name der ersten Person, die quittiert hat.</param>
/// <param name="Quittiert">Zeit der Quittung.</param>
/// <param name="Eigener">Von der handelnden Person ausgelöst.</param>
/// <param name="DarfBeenden">Die handelnde Person darf ihn beenden (selbst oder Einsatzleitung).</param>
public sealed record NotrufDto(
    Guid Id,
    Guid KontoId,
    string Name,
    double? Breite,
    double? Laenge,
    DateTimeOffset Ausgeloest,
    bool Automatisch,
    string? QuittiertVon,
    DateTimeOffset? Quittiert,
    bool Eigener,
    bool DarfBeenden);

/// <summary>Wassertemperatur des Einsatzes.</summary>
/// <param name="Grad">°C.</param>
/// <param name="Quelle">«manuell» oder «station».</param>
/// <param name="Station">Messstation mit Distanz.</param>
/// <param name="Zeit">Gesetzt bzw. gemessen.</param>
public sealed record WassertemperaturDto(double Grad, string Quelle, string? Station, DateTimeOffset? Zeit);

/// <summary>Eine laufende Wasserzeit.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Person.</param>
/// <param name="Name">Name.</param>
/// <param name="Start">Beginn.</param>
/// <param name="Kaelteschutz">none, wet oder dry.</param>
/// <param name="RichtwertS">Richtwert in Sekunden.</param>
/// <param name="Stufe">0 im Rahmen, 1 Vorwarnung, 2 Richtwert erreicht.</param>
/// <param name="Automatisch">Über den Standort erkannt.</param>
public sealed record WasserzeitDto(Guid Id, Guid KontoId, string Name, DateTimeOffset Start, string Kaelteschutz, int RichtwertS, int Stufe, bool Automatisch);

/// <summary>Kälteschutz einer Person im Einsatz.</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Kaelteschutz">none, wet oder dry.</param>
public sealed record KaelteschutzDto(Guid KontoId, string Kaelteschutz);

/// <summary>Offene Totmann-Meldung.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Überwachte Person.</param>
/// <param name="Name">Name.</param>
/// <param name="Art">«stillstand» oder «verloren».</param>
/// <param name="Beginn">Beginn der Meldung.</param>
/// <param name="Eskaliert">Der Einsatzleitung gemeldet.</param>
/// <param name="Breite">Letzter Standort.</param>
/// <param name="Laenge">Letzter Standort.</param>
/// <param name="StandortZeit">Zeit des letzten Standorts.</param>
/// <param name="Eigene">Rückfrage an die handelnde Person.</param>
public sealed record TotmannDto(Guid Id, Guid KontoId, string Name, string Art, DateTimeOffset Beginn, bool Eskaliert, double? Breite, double? Laenge, DateTimeOffset? StandortZeit, bool Eigene);

/// <summary>Hinweis für den Kopf des Menüs.</summary>
/// <param name="Art">z. B. «wasserzeit».</param>
/// <param name="Schluessel">Eindeutiger Schlüssel (für das Ausblenden).</param>
/// <param name="Text">Hinweistext.</param>
/// <param name="Stufe">Stufe.</param>
/// <param name="Zeit">Zeitpunkt.</param>
public sealed record HinweisDto(string Art, string Schluessel, string Text, string Stufe, DateTimeOffset Zeit);

/// <summary>Notruf auslösen mit Standort (falls bekannt).</summary>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
public sealed record NotrufAnfrage(double? Breite, double? Laenge);

/// <summary>Wasserzeit starten bzw. beenden; ohne Person für sich selbst.</summary>
/// <param name="KontoId">Andere Person (nur Einsatzleitung).</param>
/// <param name="Kaelteschutz">Kälteschutz beim Start.</param>
public sealed record WasserzeitAnfrage(Guid? KontoId, string? Kaelteschutz);

/// <summary>Kälteschutz im Einsatz setzen.</summary>
/// <param name="KontoId">Andere Person (nur Einsatzleitung).</param>
/// <param name="Kaelteschutz">none, wet oder dry.</param>
public sealed record KaelteschutzAnfrage(Guid? KontoId, string Kaelteschutz);

/// <summary>Wassertemperatur von Hand; leer = wieder von der Messstation.</summary>
/// <param name="Grad">°C (−2 bis 35).</param>
public sealed record WassertemperaturAnfrage(double? Grad);

/// <summary>Antwort auf eine Totmann-Meldung: «ok» (Person) oder «kontakt» (Einsatzleitung).</summary>
/// <param name="Antwort">ok oder kontakt.</param>
public sealed record TotmannAntwortAnfrage(string Antwort);

/// <summary>Persönlicher Kälteschutz im Profil.</summary>
/// <param name="Kaelteschutz">Vorgabe oder leer.</param>
/// <param name="Angeboten">Angebotene Kälteschutze.</param>
public sealed record PersoenlicherKaelteschutzDto(string? Kaelteschutz, IReadOnlyList<string> Angeboten);

/// <summary>Einstellungen der Sicherheit (Recht «Funktionen einstellen»).</summary>
/// <param name="Notruf">Notruf.</param>
/// <param name="Wasserzeit">Wasserzeit.</param>
/// <param name="Totmann">Totmann.</param>
public sealed record SicherheitseinstellungenDto(NotrufeinstellungenDto Notruf, WasserzeiteinstellungenDto Wasserzeit, TotmanneinstellungenDto Totmann);

/// <summary>Einstellungen des Notrufs (SO-06).</summary>
/// <param name="Empfaenger">nahe, leitung oder alle.</param>
/// <param name="UmkreisKm">0.1 bis 50.</param>
/// <param name="HaltenS">1 bis 5.</param>
/// <param name="CountdownS">0 bis 10.</param>
/// <param name="Bestaetigen">Bestätigen.</param>
public sealed record NotrufeinstellungenDto(string Empfaenger, double UmkreisKm, int HaltenS, int CountdownS, bool Bestaetigen);

/// <summary>Einstellungen der Wasserzeit.</summary>
/// <param name="Baender">Temperaturgrenzen in °C.</param>
/// <param name="Minuten">Richtwerte je Kälteschutz.</param>
/// <param name="Aus">Nicht angebotene Kälteschutze.</param>
/// <param name="Standard">Vorgabe der Organisation.</param>
/// <param name="VorwarnungProzent">50 bis 95.</param>
/// <param name="Stufe">Stufe der Meldungen.</param>
/// <param name="Automatisch">Aufenthalt im Wasser erkennen.</param>
/// <param name="AutomatischS">10 bis 600.</param>
/// <param name="StoppS">30 bis 1800.</param>
/// <param name="AbstandM">5 bis 80.</param>
/// <param name="UmkreisKm">1 bis 100.</param>
public sealed record WasserzeiteinstellungenDto(
    IReadOnlyList<double> Baender,
    IReadOnlyDictionary<string, IReadOnlyList<int>> Minuten,
    IReadOnlyList<string> Aus,
    string Standard,
    int VorwarnungProzent,
    string Stufe,
    bool Automatisch,
    int AutomatischS,
    int StoppS,
    int AbstandM,
    int UmkreisKm);

/// <summary>Einstellungen des Totmanns (TM-07).</summary>
/// <param name="Rollen">Überwachte Spezialrollen.</param>
/// <param name="Optionen">Überwachte Einrückoptionen.</param>
/// <param name="Wasser">Laufende Wasserzeit überwachen.</param>
/// <param name="StillMin">1 bis 60.</param>
/// <param name="StillM">5 bis 200.</param>
/// <param name="AntwortS">15 bis 600.</param>
/// <param name="NotrufS">0 bis 1800, 0 = nie.</param>
/// <param name="Verloren">Fehlende Standorte melden.</param>
/// <param name="VerlorenMin">1 bis 60.</param>
/// <param name="VerlorenStufe">Stufe.</param>
/// <param name="Bewegung">Bewegungssensor zählt.</param>
public sealed record TotmanneinstellungenDto(
    IReadOnlyList<Guid> Rollen,
    IReadOnlyList<Guid> Optionen,
    bool Wasser,
    int StillMin,
    int StillM,
    int AntwortS,
    int NotrufS,
    bool Verloren,
    int VerlorenMin,
    string VerlorenStufe,
    bool Bewegung);

/// <summary>Persönliche Vorgabe des Kälteschutzes setzen.</summary>
/// <param name="Kaelteschutz">none, wet oder dry; leer entfernt die Vorgabe.</param>
public sealed record MeinKaelteschutzAnfrage(string? Kaelteschutz);

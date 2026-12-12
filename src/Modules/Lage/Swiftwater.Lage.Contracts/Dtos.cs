using Swiftwater.SharedKernel;

namespace Swiftwater.Lage.Contracts;

/// <summary>Form einer Markierung oder eines festen Standorts.</summary>
public enum Lageform
{
    Punkt,
    Bereich,
    Linie,
}

/// <summary>Wirkung einer Eigenschaft fester Standorte (MB-14).</summary>
public enum StandortWirkung
{
    Anzeige,
    Warnung,
    Sperre,
    Schwall,
}

/// <summary>Ergebnis des Abgleichs mit der Quelle (MB-17).</summary>
public enum Abgleichstatus
{
    Aktuell,
    Geaendert,
    Entfernt,
}

// ---------- Lage im Einsatz ----------

/// <summary>PLS des Einsatzes (SG-01, SG-03).</summary>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Beginn der Drift.</param>
/// <param name="Alarmzeit">Zeit = Alarmeingang (nicht eigens gesetzt).</param>
public sealed record PlsDto(double Breite, double Laenge, DateTimeOffset Zeit, bool Alarmzeit);

/// <summary>PLS eines Rettlings (SG-02).</summary>
/// <param name="RettlingId">Rettling.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Beginn der Drift.</param>
public sealed record RettlingPlsDto(Guid RettlingId, double Breite, double Laenge, DateTimeOffset Zeit);

/// <summary>Markierung, Bereich oder Linie der Einsatzleitung (MB-01, MB-12).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Form">Punkt, Bereich oder Linie.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Symbol">Einsatzsymbol (MB-13).</param>
/// <param name="Punkte">[Breite, Länge] je Punkt.</param>
/// <param name="ErstelltVon">Konto.</param>
/// <param name="Erstellt">Zeitpunkt.</param>
/// <param name="KonzeptId">Aus diesem Einsatzkonzept geladen (KZ-06).</param>
/// <param name="AuftragRolleId">Posten: Spezialrolle als Auftrag (KZ-03).</param>
public sealed record MarkierungDto(Guid Id, Lageform Form, string Name, string Farbe, string? Symbol, IReadOnlyList<double[]> Punkte, Guid? ErstelltVon, DateTimeOffset Erstellt, Guid? KonzeptId = null, Guid? AuftragRolleId = null);

/// <summary>Flusssperren im Einsatz (SG-18).</summary>
/// <param name="An">Flusssperren werden berücksichtigt.</param>
/// <param name="Aus">Einzeln ausgenommene feste Standorte.</param>
public sealed record FlusssperrenDto(bool An, IReadOnlyList<Guid> Aus);

/// <summary>Stand der abgesuchten Strecken (SG-20, SG-24); die Geräte laden die Zeilen nur bei geändertem Stand.</summary>
/// <param name="Stand">Ändert sich mit jeder Zeile oder Meldung.</param>
/// <param name="Sichtweite">Sichtweite über das Ufergebiet hinaus (m).</param>
/// <param name="Verblassen">Stunden bis zum Verblassen.</param>
public sealed record AbsuchestandDto(string Stand, int Sichtweite, int Verblassen);

/// <summary>Lage eines Einsatzes für die Karte; Teile ausgeschalteter Funktionen fehlen (FU-02).</summary>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="Pls">PLS des Einsatzes.</param>
/// <param name="RettlingPls">PLS der Rettlinge.</param>
/// <param name="Fliessgeschwindigkeit">m/s.</param>
/// <param name="FliessQuelle">Quelle, wenn aus einer Vorhersage übernommen.</param>
/// <param name="Flusssperren">Flusssperren (Funktion Suchgebiet).</param>
/// <param name="Markierungen">Markierungen (Funktion «poi»).</param>
/// <param name="Absuche">Abgesuchte Strecken (Funktionen «swept» und «area»).</param>
/// <param name="Einstellungen">Kartenanbieter des Typs und Einstellungen der Organisation.</param>
public sealed record LagebildDto(
    Guid EinsatzId,
    PlsDto? Pls,
    IReadOnlyList<RettlingPlsDto> RettlingPls,
    double? Fliessgeschwindigkeit,
    string? FliessQuelle,
    FlusssperrenDto? Flusssperren,
    IReadOnlyList<MarkierungDto> Markierungen,
    AbsuchestandDto? Absuche,
    LageeinstellungenDto Einstellungen);

/// <summary>PLS setzen oder verschieben; ohne Zeit gilt der Alarmeingang.</summary>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Beginn der Drift.</param>
public sealed record PlsAnfrage(double Breite, double Laenge, DateTimeOffset? Zeit);

/// <summary>Fliessgeschwindigkeit setzen (SG-04).</summary>
/// <param name="MeterProSekunde">0 bis 15 m/s; km/h rechnet das Gerät um.</param>
/// <param name="Quelle">Übernommen aus einer Vorhersage, z. B. Name der Messstation.</param>
public sealed record FliessgeschwindigkeitAnfrage(double MeterProSekunde, string? Quelle);

/// <summary>Flusssperren schalten (SG-18): alle (An) und/oder einen Standort (StandortId, Aus).</summary>
/// <param name="An">Alle berücksichtigen bzw. nicht.</param>
/// <param name="StandortId">Einzelner fester Standort.</param>
/// <param name="Aus">Standort ausnehmen (true) bzw. wieder berücksichtigen.</param>
public sealed record FlusssperrenAnfrage(bool? An, Guid? StandortId, bool? Aus);

/// <summary>Markierung setzen (MB-01, MB-12, MB-13).</summary>
/// <param name="Form">Punkt, Bereich oder Linie.</param>
/// <param name="Name">Bezeichnung; mit Symbol optional.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Symbol">Einsatzsymbol (nur Punkte).</param>
/// <param name="Punkte">[Breite, Länge] je Punkt.</param>
public sealed record MarkierungAnfrage(Lageform Form, string? Name, string? Farbe, string? Symbol, IReadOnlyList<double[]> Punkte);

/// <summary>Besuchte Rasterzelle (SG-20).</summary>
/// <param name="Breite">Zelle.</param>
/// <param name="Laenge">Zelle.</param>
/// <param name="Zeit">Letzte Meldung.</param>
/// <param name="KontoId">Wer zuletzt.</param>
public sealed record AbsuchepunktDto(double Breite, double Laenge, DateTimeOffset Zeit, Guid? KontoId);

/// <summary>Von Hand markierter Abschnitt (SG-22).</summary>
/// <param name="Schluessel">«OSM-Weg-ID:Nummer».</param>
/// <param name="Zeit">Zeitpunkt.</param>
/// <param name="Abgesucht">Abgesucht bzw. zurückgesetzt.</param>
/// <param name="KontoId">Wer.</param>
public sealed record AbschnittDto(string Schluessel, DateTimeOffset Zeit, bool Abgesucht, Guid? KontoId);

/// <summary>Zeilen der abgesuchten Strecken ab einem Zeitpunkt.</summary>
/// <param name="Punkte">Rasterzellen.</param>
/// <param name="Abschnitte">Abschnitte.</param>
/// <param name="Jetzt">Serverzeit für die nächste Abfrage.</param>
public sealed record AbsucheDto(IReadOnlyList<AbsuchepunktDto> Punkte, IReadOnlyList<AbschnittDto> Abschnitte, DateTimeOffset Jetzt);

/// <summary>Abschnitte als abgesucht bzw. nicht abgesucht markieren (SG-22).</summary>
/// <param name="Abschnitte">Schlüssel, höchstens 5000.</param>
/// <param name="Abgesucht">Abgesucht bzw. zurücksetzen.</param>
/// <param name="LaengeMeter">Länge für das Log.</param>
public sealed record AbschnitteAnfrage(IReadOnlyList<string> Abschnitte, bool Abgesucht, double? LaengeMeter);

// ---------- Feste Standorte ----------

/// <summary>Kategorie fester Standorte (MB-07).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Eingeblendet">Standardmässig eingeblendet.</param>
/// <param name="Sortierung">Reihenfolge.</param>
/// <param name="Priorisiert">Standorte im Fenster «Markierungen» immer zuoberst (MB-18).</param>
public sealed record StandortkategorieDto(Guid Id, string Name, bool Eingeblendet, int Sortierung, bool Priorisiert = false);

/// <summary>Kategorie anlegen oder ändern.</summary>
/// <param name="Name">Name.</param>
/// <param name="Eingeblendet">Standardmässig eingeblendet.</param>
/// <param name="Priorisiert">Standorte im Fenster «Markierungen» immer zuoberst (MB-18).</param>
public sealed record StandortkategorieAnfrage(string? Name, bool Eingeblendet, bool Priorisiert = false);

/// <summary>Eigenschaft fester Standorte (MB-14).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Symbol">Kurzzeichen oder Emoji.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Wirkung">Wirkung.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Sortierung">Reihenfolge.</param>
public sealed record StandorteigenschaftDto(Guid Id, string Name, string? Symbol, string? Farbe, StandortWirkung Wirkung, bool Aktiv, int Sortierung);

/// <summary>Eigenschaft anlegen oder ändern.</summary>
/// <param name="Name">Name.</param>
/// <param name="Symbol">Kurzzeichen oder Emoji.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Wirkung">Wirkung.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record StandorteigenschaftAnfrage(string? Name, string? Symbol, string? Farbe, StandortWirkung Wirkung, bool Aktiv);

/// <summary>Navigationspunkt (MB-15).</summary>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Notiz">Kommentar.</param>
public sealed record NavigationspunktDto(double Breite, double Laenge, string? Notiz);

/// <summary>Stand eines Objekts der Geodaten (MB-16).</summary>
/// <param name="Ref">OSM-Kennung.</param>
/// <param name="Art">Objektart.</param>
/// <param name="Name">Name.</param>
/// <param name="Gewaesser">Gewässer.</param>
/// <param name="Merkmale">OSM-Merkmale.</param>
/// <param name="Breite">Bezugspunkt.</param>
/// <param name="Laenge">Bezugspunkt.</param>
/// <param name="Punkte">Linie oder Fläche.</param>
/// <param name="Linie">Punkte bilden eine Linie.</param>
public sealed record QuellstandDto(string Ref, string Art, string Name, string? Gewaesser, IReadOnlyDictionary<string, string> Merkmale, double Breite, double Laenge, IReadOnlyList<double[]>? Punkte, bool Linie);

/// <summary>Abweichung eines Objekts (MB-17).</summary>
/// <param name="Ref">OSM-Kennung.</param>
/// <param name="NeuerName">Neuer Name.</param>
/// <param name="Merkmale">Geänderte Merkmale.</param>
/// <param name="Form">Form geändert.</param>
/// <param name="Verschoben">Verschiebung in Metern.</param>
/// <param name="Entfernt">Nicht mehr vorhanden.</param>
public sealed record AbweichungDto(string Ref, string? NeuerName, IReadOnlyList<string> Merkmale, bool Form, int? Verschoben, bool Entfernt);

/// <summary>Verknüpfung mit den Geodaten (MB-17).</summary>
/// <param name="Objekte">Übernommener Stand.</param>
/// <param name="Uebernommen">Zeitpunkt.</param>
/// <param name="Geprueft">Letzter Abgleich.</param>
/// <param name="Status">Ergebnis des Abgleichs.</param>
/// <param name="Neu">Neuer Stand bei Abweichung.</param>
/// <param name="Abweichungen">Abweichungen.</param>
public sealed record StandortquelleDto(IReadOnlyList<QuellstandDto> Objekte, DateTimeOffset? Uebernommen, DateTimeOffset? Geprueft, Abgleichstatus? Status, IReadOnlyList<QuellstandDto> Neu, IReadOnlyList<AbweichungDto> Abweichungen);

/// <summary>Fester Standort (MB-03, MB-08, MB-11).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Form">Form.</param>
/// <param name="Punkte">[Breite, Länge] je Punkt.</param>
/// <param name="Breite">Bezugspunkt.</param>
/// <param name="Laenge">Bezugspunkt.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="KategorieId">Kategorie.</param>
/// <param name="Sortierung">Reihenfolge in der Kategorie.</param>
/// <param name="Eigenschaften">Eigenschaften.</param>
/// <param name="Navigation">Navigationspunkte.</param>
/// <param name="Quelle">Verknüpfung mit den Geodaten (nur in der Verwaltung).</param>
public sealed record FesterStandortDto(
    Guid Id,
    string Name,
    string? Beschreibung,
    string? Kuerzel,
    string? Farbe,
    Lageform Form,
    IReadOnlyList<double[]> Punkte,
    double Breite,
    double Laenge,
    bool Aktiv,
    Guid? KategorieId,
    int? Sortierung,
    IReadOnlyList<Guid> Eigenschaften,
    IReadOnlyList<NavigationspunktDto> Navigation,
    StandortquelleDto? Quelle);

/// <summary>Festen Standort anlegen oder ändern.</summary>
/// <param name="Name">Name; leer beim Übernehmen = Name des Objekts.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Form">Form.</param>
/// <param name="Punkte">[Breite, Länge] je Punkt; beim Übernehmen leer = aus dem Objekt.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="KategorieId">Kategorie.</param>
/// <param name="Eigenschaften">Eigenschaften.</param>
/// <param name="Navigation">Navigationspunkte; null = unverändert.</param>
public sealed record FesterStandortAnfrage(
    string? Name,
    string? Beschreibung,
    string? Kuerzel,
    string? Farbe,
    Lageform Form,
    IReadOnlyList<double[]>? Punkte,
    bool Aktiv,
    Guid? KategorieId,
    IReadOnlyList<Guid>? Eigenschaften,
    IReadOnlyList<NavigationspunktDto>? Navigation);

/// <summary>Objekte der Geodaten als festen Standort übernehmen (MB-16); mehrere = zusammengefasst.</summary>
/// <param name="Objekte">1 bis 20 Objekte.</param>
/// <param name="Standort">Angaben; fehlende aus dem Objekt und den Vorgaben der Objektart.</param>
public sealed record UebernehmenAnfrage(IReadOnlyList<QuellstandDto> Objekte, FesterStandortAnfrage? Standort);

/// <summary>Abweichung bestätigen, Verknüpfung lösen oder neuen Stand übernehmen.</summary>
/// <param name="Aktion">«bestaetigen», «loesen» oder «uebernehmen» (Lage und Name aus dem neuen Stand).</param>
public sealed record QuelleAnfrage(string Aktion);

/// <summary>Ergebnis eines Abgleichs.</summary>
/// <param name="Geprueft">Geprüfte Standorte.</param>
/// <param name="Geaendert">Mit Abweichung.</param>
/// <param name="Entfernt">Nicht mehr vorhanden.</param>
/// <param name="Fehlgeschlagen">Quelle nicht erreichbar.</param>
public sealed record AbgleichDto(int Geprueft, int Geaendert, int Entfernt, int Fehlgeschlagen);

/// <summary>Eintrag um eine Stelle verschieben.</summary>
/// <param name="Richtung">-1 = nach oben, 1 = nach unten.</param>
public sealed record VerschiebenAnfrage(int Richtung);

/// <summary>Feste Standorte mit Kategorien und Eigenschaften (MB-05: auch ohne Einsatz).</summary>
/// <param name="Kategorien">Kategorien.</param>
/// <param name="Eigenschaften">Eigenschaften.</param>
/// <param name="Standorte">Standorte (in der Einsatz-App nur aktive).</param>
public sealed record FesteStandorteDto(IReadOnlyList<StandortkategorieDto> Kategorien, IReadOnlyList<StandorteigenschaftDto> Eigenschaften, IReadOnlyList<FesterStandortDto> Standorte);

// ---------- Einstellungen ----------

/// <summary>Kartenanbieter für die Karte (KA-13).</summary>
/// <param name="Schluessel">Kennung.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Art">sat, topo, street oder vec.</param>
/// <param name="Url">Kachel-Adresse.</param>
/// <param name="Subdomains">Werte für {s}.</param>
/// <param name="Quellenangabe">Quellenangabe.</param>
/// <param name="QuellenLink">Link der Quellenangabe.</param>
/// <param name="MaxZoom">Grösste Zoomstufe.</param>
/// <param name="NativZoom">Grösste Zoomstufe des Anbieters.</param>
/// <param name="Abdeckung">[Süd, West, Nord, Ost] oder null.</param>
public sealed record KarteDto(string Schluessel, string Name, string Art, string Url, string? Subdomains, string Quellenangabe, string? QuellenLink, int MaxZoom, int NativZoom, IReadOnlyList<double>? Abdeckung);

/// <summary>Kartenanbieter im Katalog der Verwaltung (KA-13, KA-15).</summary>
/// <param name="Karte">Anbieter.</param>
/// <param name="Website">Website.</param>
/// <param name="Bedingungen">Nutzungsbedingungen.</param>
/// <param name="Lizenz">Lizenz.</param>
/// <param name="Gebiet">Abdeckung in Worten.</param>
/// <param name="Hinweis">Hinweis.</param>
/// <param name="Verfuegbar">Wählbar (eigene Karte nur, wenn eingerichtet).</param>
public sealed record KartenkatalogDto(KarteDto Karte, string Website, string Bedingungen, string Lizenz, string Gebiet, string Hinweis, bool Verfuegbar);

/// <summary>Einsatzsymbol (MB-13).</summary>
/// <param name="Schluessel">Datei sym/Schlüssel.svg.</param>
/// <param name="Satz">Symbolsatz.</param>
/// <param name="Kategorie">Gruppe.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="AnkerUnten">Steht auf dem Punkt.</param>
public sealed record EinsatzsymbolDto(string Schluessel, string Satz, string Kategorie, string Name, bool AnkerUnten);

/// <summary>Einstellungen der Lage für die Einsatz-App.</summary>
/// <param name="Karten">Anbieter in der Reihenfolge.</param>
/// <param name="StandardKarte">Standard.</param>
/// <param name="Koordinatensystem">Vorgabe der Organisation.</param>
/// <param name="StandortNaeheKm">Distanz «im Einsatzgebiet».</param>
/// <param name="Symbole">Wählbare Symbole.</param>
/// <param name="OhneSymbol">Markierungen ohne Symbol erlaubt.</param>
/// <param name="NavigationsApps">Eingeschaltete Navigations-Apps.</param>
/// <param name="NavigationStandard">Standard.</param>
/// <param name="Vergleichsgeschwindigkeiten">km/h.</param>
/// <param name="ObjektartenImEinsatz">In der Geodaten-Ebene angebotene Objektarten.</param>
public sealed record LageeinstellungenDto(
    IReadOnlyList<KarteDto> Karten,
    string StandardKarte,
    string Koordinatensystem,
    double StandortNaeheKm,
    IReadOnlyList<EinsatzsymbolDto> Symbole,
    bool OhneSymbol,
    IReadOnlyList<string> NavigationsApps,
    string NavigationStandard,
    IReadOnlyList<double> Vergleichsgeschwindigkeiten,
    IReadOnlyList<string> ObjektartenImEinsatz);

/// <summary>Kartenanbieter je Einsatztyp.</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Aus">Ausgeschaltete Anbieter.</param>
/// <param name="Standard">Standard des Typs.</param>
public sealed record TypKartenDto(Guid EinsatztypId, IReadOnlyList<string> Aus, string? Standard);

/// <summary>Vorgaben je Objektart (MB-16).</summary>
/// <param name="Art">Objektart.</param>
/// <param name="KategorieId">Kategorie.</param>
/// <param name="Eigenschaften">Eigenschaften.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="ImEinsatz">In der Einsatz-App angeboten.</param>
/// <param name="NurPunkt">Immer als Punkt übernehmen.</param>
public sealed record ObjektartVorgabeDto(string Art, Guid? KategorieId, IReadOnlyList<Guid> Eigenschaften, string? Farbe, string? Kuerzel, bool ImEinsatz, bool NurPunkt);

/// <summary>Einstellungen «Karte» (Recht «Karte einstellen»).</summary>
/// <param name="Karten">Eingeschaltete Anbieter.</param>
/// <param name="Reihenfolge">Reihenfolge aller Anbieter.</param>
/// <param name="StandardKarte">Standard.</param>
/// <param name="KartenJeTyp">Abweichungen je Einsatztyp.</param>
/// <param name="Koordinatensystem">lv95, lv03, wgs84, wgs84dms.</param>
/// <param name="StandortNaeheKm">Distanz «im Einsatzgebiet».</param>
/// <param name="Symbolsaetze">Eingeschaltete Symbolsätze.</param>
/// <param name="SymboleAus">Ausgeschaltete Symbole.</param>
/// <param name="OhneSymbol">Markierungen ohne Symbol erlaubt.</param>
public sealed record KarteneinstellungenDto(
    IReadOnlyList<string> Karten,
    IReadOnlyList<string> Reihenfolge,
    string StandardKarte,
    IReadOnlyList<TypKartenDto> KartenJeTyp,
    string Koordinatensystem,
    double StandortNaeheKm,
    IReadOnlyList<string> Symbolsaetze,
    IReadOnlyList<string> SymboleAus,
    bool OhneSymbol);

/// <summary>Einstellungen der Funktionen (Recht «Funktionen einstellen»).</summary>
/// <param name="NavigationAus">Ausgeschaltete Navigations-Apps.</param>
/// <param name="NavigationStandard">Standard.</param>
/// <param name="Vergleichsgeschwindigkeiten">km/h, höchstens 5.</param>
/// <param name="AbsucheSichtweite">m, 0 bis 200.</param>
/// <param name="AbsucheVerblassen">Stunden, 1 bis 48.</param>
public sealed record LagefunktionenDto(IReadOnlyList<string> NavigationAus, string NavigationStandard, IReadOnlyList<double> Vergleichsgeschwindigkeiten, int AbsucheSichtweite, int AbsucheVerblassen);

/// <summary>Alle Einstellungen der Lage mit Katalogen für die Verwaltung.</summary>
/// <param name="Karte">Einstellungen «Karte».</param>
/// <param name="Funktionen">Einstellungen der Funktionen.</param>
/// <param name="Objektarten">Vorgaben je Objektart.</param>
/// <param name="Katalog">Kartenanbieter.</param>
/// <param name="Symbole">Alle Einsatzsymbole.</param>
/// <param name="Symbolsaetze">Symbolsätze (Schlüssel, Name).</param>
/// <param name="NavigationsApps">Alle Navigations-Apps.</param>
/// <param name="Koordinatensysteme">Alle Koordinatensysteme.</param>
public sealed record LageverwaltungDto(
    KarteneinstellungenDto Karte,
    LagefunktionenDto Funktionen,
    IReadOnlyList<ObjektartVorgabeDto> Objektarten,
    IReadOnlyList<KartenkatalogDto> Katalog,
    IReadOnlyList<EinsatzsymbolDto> Symbole,
    IReadOnlyList<string[]> Symbolsaetze,
    IReadOnlyList<string> NavigationsApps,
    IReadOnlyList<string> Koordinatensysteme);

/// <summary>Ein Punkt in WGS84.</summary>
/// <param name="Breite">Breite.</param>
/// <param name="Laenge">Länge.</param>
public sealed record OrtDto(double Breite, double Laenge);

/// <summary>Fester Standort mit Name und Bezugspunkt.</summary>
public sealed record BenannterOrtDto(Guid Id, string Name, double Breite, double Laenge);

/// <summary>Bezugspunkte eines Einsatzes für andere Module (z. B. Messstationen, Wassertemperatur, Unwetter).</summary>
public interface IEinsatzorte
{
    /// <summary>PLS des Einsatzes und der Rettlinge, ohne Prüfung der Rechte (nur für interne Abläufe).</summary>
    Task<IReadOnlyList<OrtDto>> PlsAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>PLS, Rettlinge und alle Punkte der Markierungen, Bereiche und Linien des Einsatzes (Relevanzzone, HE-04).</summary>
    Task<IReadOnlyList<OrtDto>> LageorteAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Bezugspunkte der aktiven festen Standorte des Mandanten (HE-05).</summary>
    Task<IReadOnlyList<OrtDto>> FesteStandorteAsync(CancellationToken ct);

    /// <summary>Aktive feste Standorte mit einer Eigenschaft der Wirkung «Schwallbetrieb» (PA-20).</summary>
    Task<IReadOnlyList<BenannterOrtDto>> SchwallbetriebeAsync(CancellationToken ct);

    /// <summary>PLS ohne Person setzen, z. B. aus den Koordinaten eines E-Mail-Alarms (EM-05); im Log «System».</summary>
    Task<Result> SystemPlsAsync(Guid einsatzId, DateTimeOffset alarmzeit, double breite, double laenge, CancellationToken ct);

    /// <summary>
    /// PLS aus einem Übungselement (UE-02): des Einsatzes (<paramref name="rettlingNummer"/> leer) oder eines Rettlings,
    /// mit Zeitpunkt; <paramref name="akteur"/> leer = automatische Freigabe, im Log «System».
    /// </summary>
    Task<Result> UebungsPlsAsync(Guid einsatzId, Guid? rettlingId, int? rettlingNummer, double breite, double laenge, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct);
}

/// <summary>Markierung, Bereich, Linie oder Posten aus einem Einsatzkonzept (KZ-05, KZ-06).</summary>
/// <param name="KonzeptId">Konzept.</param>
/// <param name="ElementId">Element des Konzepts.</param>
/// <param name="Form">Punkt, Linie oder Bereich.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Symbol">Einsatzsymbol (nur Punkte; nicht mehr aktive fallen weg).</param>
/// <param name="Punkte">[Breite, Länge].</param>
/// <param name="AuftragRolleId">Posten: Spezialrolle als Auftrag.</param>
public sealed record KonzeptmarkierungAnfrage(Guid KonzeptId, Guid ElementId, Lageform Form, string Name, string? Farbe, string? Symbol, IReadOnlyList<double[]> Punkte, Guid? AuftragRolleId);

/// <summary>Aktive Markierung eines Einsatzes für andere Module.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KonzeptId">Herkunft aus einem Konzept.</param>
/// <param name="ElementId">Element des Konzepts.</param>
/// <param name="Form">Punkt, Linie oder Bereich.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Symbol">Einsatzsymbol.</param>
/// <param name="Punkte">[Breite, Länge].</param>
public sealed record EinsatzmarkierungDto(Guid Id, Guid? KonzeptId, Guid? ElementId, Lageform Form, string Name, string Farbe, string? Symbol, IReadOnlyList<double[]> Punkte);

/// <summary>Lage eines Einsatzes für Einsatzkonzepte (KZ-05, KZ-06, KZ-09, KZ-10); Rechte prüft das Modul Konzepte.</summary>
public interface IKonzeptlage
{
    /// <summary>Setzt eine Markierung aus einem Konzept mit Log wie von Hand.</summary>
    Task<Result<Guid>> MarkierungAsync(Guid einsatzId, Guid? akteur, KonzeptmarkierungAnfrage daten, CancellationToken ct);

    /// <summary>Aktive Markierungen, Bereiche und Linien des Einsatzes.</summary>
    Task<IReadOnlyList<EinsatzmarkierungDto>> MarkierungenAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Entfernt alle aktiven Markierungen eines Konzepts; gibt die Anzahl zurück.</summary>
    Task<int> KonzeptEntfernenAsync(Guid einsatzId, Guid konzeptId, Guid? akteur, CancellationToken ct);
}

/// <summary>Markierung, Bereich oder Linie mit Lebensdauer (Replay, AR-04).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Form">Punkt, Linie oder Bereich.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Symbol">Einsatzsymbol.</param>
/// <param name="Punkte">[Breite, Länge].</param>
/// <param name="Erstellt">Gesetzt.</param>
/// <param name="Entfernt">Entfernt oder null.</param>
public sealed record LageverlaufMarkierung(Guid Id, Lageform Form, string Name, string Farbe, string? Symbol, IReadOnlyList<double[]> Punkte, DateTimeOffset Erstellt, DateTimeOffset? Entfernt);

/// <summary>PLS des Einsatzes (Rettling leer) oder eines Rettlings.</summary>
/// <param name="RettlingId">Rettling oder leer.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Zeitpunkt; leer = Alarmeingang.</param>
public sealed record LageverlaufPls(Guid? RettlingId, double Breite, double Laenge, DateTimeOffset? Zeit);

/// <summary>Lage eines Einsatzes über die ganze Dauer (Replay, AR-04).</summary>
/// <param name="Markierungen">Alle Markierungen, auch entfernte.</param>
/// <param name="Pls">PLS des Einsatzes und der Rettlinge (Stand am Ende).</param>
public sealed record LageverlaufDto(IReadOnlyList<LageverlaufMarkierung> Markierungen, IReadOnlyList<LageverlaufPls> Pls);

/// <summary>Lage über die ganze Dauer für das Replay; Rechte prüft der Aufrufer.</summary>
public interface ILageverlauf
{
    Task<LageverlaufDto> VerlaufAsync(Guid einsatzId, CancellationToken ct);
}

/// <summary>Aktueller Stand der Lage für das Lagebild (LO-21).</summary>
/// <param name="Pls">PLS des Einsatzes oder leer.</param>
/// <param name="RettlingPls">PLS der Rettlinge.</param>
/// <param name="Fliessgeschwindigkeit">m/s oder leer.</param>
/// <param name="Markierungen">Aktive Markierungen, Bereiche, Linien und Posten.</param>
public sealed record LagestandDto(PlsDto? Pls, IReadOnlyList<RettlingPlsDto> RettlingPls, double? Fliessgeschwindigkeit, IReadOnlyList<MarkierungDto> Markierungen);

/// <summary>Stand der Lage für Dokumente anderer Module; Rechte und Funktionen prüft der Aufrufer.</summary>
public interface ILagestand
{
    Task<LagestandDto> StandAsync(Guid einsatzId, CancellationToken ct);

    /// <summary>Aktive feste Standorte in eingeblendeten Kategorien, kurz für Partnerorganisationen (PO-06).</summary>
    Task<IReadOnlyList<FesterStandortKurzDto>> FesteStandorteAsync(CancellationToken ct);
}

/// <summary>Fester Standort ohne Verwaltungsangaben (PO-06).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Kuerzel">Kürzel.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Form">Form.</param>
/// <param name="Punkte">[Breite, Länge] je Punkt.</param>
/// <param name="Breite">Bezugspunkt.</param>
/// <param name="Laenge">Bezugspunkt.</param>
public sealed record FesterStandortKurzDto(Guid Id, string Name, string? Kuerzel, string? Farbe, Lageform Form, IReadOnlyList<double[]> Punkte, double Breite, double Laenge);

// ---------- Öffentliche Ansicht ----------

/// <summary>Flusssperre ohne Namen für die öffentliche Ansicht (OE-02).</summary>
/// <param name="Breite">Lage (WGS84).</param>
/// <param name="Laenge">Lage (WGS84).</param>
/// <param name="Form">Punkt, Linie oder Bereich.</param>
/// <param name="Punkte">Punkte der Linie bzw. des Bereichs.</param>
public sealed record OeffentlicheSperreDto(double Breite, double Laenge, Lageform Form, IReadOnlyList<double[]> Punkte);

/// <summary>Lagebild der öffentlichen Ansicht: ohne Personenbezug der Markierungen, ohne abgesuchte Strecken.</summary>
/// <param name="Lagebild">Lagebild des Einsatzes.</param>
/// <param name="Sperren">Wirksame Flusssperren für das Suchgebiet.</param>
public sealed record OeffentlichesLagebildDto(LagebildDto Lagebild, IReadOnlyList<OeffentlicheSperreDto> Sperren);

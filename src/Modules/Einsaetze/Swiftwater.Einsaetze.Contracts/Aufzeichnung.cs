namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Aufzeichnung steuern (AR-02).</summary>
/// <param name="Aktion">start, pause, fortsetzen oder stopp.</param>
public sealed record AufzeichnungAnfrage(string Aktion);

/// <summary>Einsatz mit Aufzeichnung in der Verwaltung (AR-04, AR-05).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Typname">Typ beim Start.</param>
/// <param name="Typfarbe">Farbe beim Start.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarm bzw. Beginn.</param>
/// <param name="Beendet">Ende oder null.</param>
/// <param name="Aufzeichnung">Aus, Laeuft oder Pausiert.</param>
public sealed record AufgezeichneterEinsatzDto(Guid Id, string Typname, string Typfarbe, string Meldung, DateTimeOffset Alarmzeit, DateTimeOffset? Beendet, string Aufzeichnung);

/// <summary>Aufgezeichneter Zeitraum.</summary>
/// <param name="Von">Beginn.</param>
/// <param name="Bis">Ende; leer = läuft noch.</param>
public sealed record AufzeichnungsabschnittDto(DateTimeOffset Von, DateTimeOffset? Bis);

/// <summary>Spur einer Person, eines Rettlings oder eines Helikopters (AR-03).</summary>
/// <param name="Art">Person, Rettling, Helikopter oder Fahrzeug.</param>
/// <param name="Bezug">Konto, Rettling, ICAO-Adresse oder Fahrzeug.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="SpezialrolleId">Spezialrolle am Einsatzende (nur Personen).</param>
/// <param name="Punkte">[Sekunden seit Beginn des Replays, Breite, Länge], nach Zeit.</param>
public sealed record SpurDto(string Art, string Bezug, string Name, Guid? SpezialrolleId, IReadOnlyList<double[]> Punkte);

/// <summary>Markierung, Bereich oder Linie mit Lebensdauer für das Replay.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Form">Punkt, Linie oder Bereich.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Symbol">Einsatzsymbol.</param>
/// <param name="Punkte">[Breite, Länge].</param>
/// <param name="Erstellt">Gesetzt.</param>
/// <param name="Entfernt">Entfernt oder null.</param>
public sealed record ReplaymarkierungDto(Guid Id, string Form, string Name, string Farbe, string? Symbol, IReadOnlyList<double[]> Punkte, DateTimeOffset Erstellt, DateTimeOffset? Entfernt);

/// <summary>PLS des Einsatzes bzw. eines Rettlings.</summary>
/// <param name="RettlingId">Rettling oder leer für den Einsatz.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Zeitpunkt des PLS.</param>
public sealed record ReplayPlsDto(Guid? RettlingId, double Breite, double Laenge, DateTimeOffset? Zeit);

/// <summary>Alles für das Replay eines Einsatzes (AR-04); das Suchgebiet wird nicht gezeichnet, nur der PLS.</summary>
/// <param name="Einsatz">Kopf des Einsatzes.</param>
/// <param name="Beginn">Nullpunkt der Zeitangaben der Spuren (Beginn der ersten Aufzeichnung bzw. Start).</param>
/// <param name="Ende">Ende des Zeitreglers.</param>
/// <param name="Abschnitte">Aufgezeichnete Zeiträume.</param>
/// <param name="Spuren">Spuren.</param>
/// <param name="Rollen">Spezialrollen in der Reihenfolge der Verwaltung.</param>
/// <param name="Rettlinge">Rettlinge (Stand am Einsatzende).</param>
/// <param name="Nachrichten">Nachrichten mit Standort (Nachrichten-Markierungen).</param>
/// <param name="Markierungen">Markierungen, Bereiche und Linien mit Lebensdauer.</param>
/// <param name="Pls">PLS des Einsatzes und der Rettlinge.</param>
/// <param name="Log">Einsatzlog.</param>
public sealed record ReplayDto(
    EinsatzDto Einsatz,
    DateTimeOffset Beginn,
    DateTimeOffset Ende,
    IReadOnlyList<AufzeichnungsabschnittDto> Abschnitte,
    IReadOnlyList<SpurDto> Spuren,
    IReadOnlyList<RolleImEinsatzDto> Rollen,
    IReadOnlyList<RettlingDto> Rettlinge,
    IReadOnlyList<NachrichtDto> Nachrichten,
    IReadOnlyList<ReplaymarkierungDto> Markierungen,
    IReadOnlyList<ReplayPlsDto> Pls,
    IReadOnlyList<EinsatzlogDto> Log);

/// <summary>Position eines Luftfahrzeugs für die Aufzeichnung.</summary>
/// <param name="Hex">ICAO-Adresse.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Zeit der Position.</param>
public sealed record LuftfahrzeugPosition(string Hex, string Name, double Breite, double Laenge, DateTimeOffset Zeit);

/// <summary>Position eines Fahrzeugs für die Aufzeichnung (FZ-10).</summary>
/// <param name="FahrzeugId">Fahrzeug.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Zeit">Zeit der Sichtung.</param>
public sealed record FahrzeugPosition(Guid FahrzeugId, string Name, double Breite, double Laenge, DateTimeOffset Zeit);

/// <summary>Nimmt Positionen anderer Module in die Aufzeichnung auf (AR-03), z. B. Helikopter aus dem Modul Mittel.</summary>
public interface IAufzeichnungsspur
{
    /// <summary>
    /// Speichert die Positionen, wenn der Einsatz gerade aufgezeichnet wird; je Luftfahrzeug höchstens ein Punkt
    /// alle 10 Sekunden, auch wenn mehrere Apps gleichzeitig abfragen.
    /// </summary>
    Task LuftfahrzeugeAsync(Guid einsatzId, IReadOnlyList<LuftfahrzeugPosition> positionen, CancellationToken ct);

    /// <summary>Speichert Fahrzeugpositionen (FZ-10), wenn der Einsatz aufgezeichnet wird; je Fahrzeug höchstens ein Punkt alle 10 Sekunden.</summary>
    Task FahrzeugeAsync(Guid einsatzId, IReadOnlyList<FahrzeugPosition> positionen, CancellationToken ct);
}

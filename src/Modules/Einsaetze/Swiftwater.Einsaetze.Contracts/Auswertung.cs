namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Kennzahlen eines Einsatztyps im gewählten Zeitraum (LO-02).</summary>
/// <param name="EinsatztypId">Typ.</param>
/// <param name="Typname">Name des Typs beim letzten Einsatz.</param>
/// <param name="Typfarbe">Farbe des Typs beim letzten Einsatz.</param>
/// <param name="Anzahl">Beendete Einsätze (inkl. Übungen).</param>
/// <param name="Uebungen">Davon aus einer Planung gestartet.</param>
/// <param name="DauerSekunden">Summe der Dauer von Alarm bis Ende.</param>
/// <param name="DauerMittel">Mittlere Dauer in Sekunden.</param>
/// <param name="TeilnehmendeMittel">Mittlere Zahl der Teilnehmenden.</param>
/// <param name="ReaktionMittel">Mittlere Reaktionszeit (Alarm bis Annahme) in Sekunden; ohne Übungen.</param>
/// <param name="Rettlinge">Erfasste Rettlinge.</param>
public sealed record TypKennzahlenDto(
    Guid EinsatztypId,
    string Typname,
    string Typfarbe,
    int Anzahl,
    int Uebungen,
    double DauerSekunden,
    double? DauerMittel,
    double? TeilnehmendeMittel,
    double? ReaktionMittel,
    int Rettlinge);

/// <summary>Beendeter Einsatz in der Statistik (LO-02).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="EinsatztypId">Typ.</param>
/// <param name="Typname">Typ beim Start.</param>
/// <param name="Typfarbe">Farbe beim Start.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarm.</param>
/// <param name="Beendet">Ende.</param>
/// <param name="Uebung">Aus einer Planung gestartet.</param>
/// <param name="Teilnehmende">Personen mit Teilnahme.</param>
/// <param name="ReaktionMittel">Mittlere Reaktionszeit in Sekunden.</param>
/// <param name="Rettlinge">Erfasste Rettlinge.</param>
/// <param name="Aufgezeichnet">Es gibt ein Replay.</param>
/// <param name="Review">After Action Review: keins, wip, rel, nr, gesichert (nur als PDF) oder gesperrt (anonymisiert, LO-15).</param>
public sealed record StatistikEinsatzDto(
    Guid Id,
    Guid EinsatztypId,
    string Typname,
    string Typfarbe,
    string Meldung,
    DateTimeOffset Alarmzeit,
    DateTimeOffset Beendet,
    bool Uebung,
    int Teilnehmende,
    double? ReaktionMittel,
    int Rettlinge,
    bool Aufgezeichnet,
    string Review = "keins");

/// <summary>Einsatzstatistik (LO-02): Kennzahlen je Typ getrennt und die Einsätze.</summary>
/// <param name="Typen">Kennzahlen je Typ, nach Anzahl.</param>
/// <param name="Einsaetze">Einsätze, neuste zuerst.</param>
public sealed record EinsatzstatistikDto(IReadOnlyList<TypKennzahlenDto> Typen, IReadOnlyList<StatistikEinsatzDto> Einsaetze);

/// <summary>Anzahl je Bezeichnung.</summary>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Anzahl">Anzahl.</param>
public sealed record AnzahlDto(string Name, int Anzahl);

/// <summary>Kennzahlen einer Person (LO-05, LO-06).</summary>
/// <param name="KontoId">Konto.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Einsaetze">Teilnahmen an Einsätzen.</param>
/// <param name="Uebungen">Teilnahmen an Übungen.</param>
/// <param name="Sekunden">Einsatzzeit (Summe der Teilnahmeabschnitte).</param>
/// <param name="ReaktionMittel">Mittlere Zeit von Alarm bis Annahme in Sekunden; ohne Übungen.</param>
/// <param name="Meter">Zurückgelegter Weg laut Aufzeichnung.</param>
/// <param name="Einrueckoptionen">Zuletzt gewählte Einrückoption je Teilnahme.</param>
/// <param name="Suchgebiet">Teilnahmen, bei denen die Person das Suchgebiet erreicht hat (EK-06).</param>
/// <param name="Fahrten">Erkannte Fahrten (EK-05).</param>
/// <param name="FahrtMeter">Fahrstrecke in Metern (Luftlinie je Abschnitt).</param>
/// <param name="EintreffMittel">Ø Sekunden vom Einrücken bis «Vor Ort» (ST-11); null ohne Eintreffen.</param>
/// <param name="VorOrtSekunden">Zeit vor Ort in Sekunden (ST-11).</param>
/// <param name="Wassersekunden">Wasserzeit in Sekunden (WZT-08).</param>
public sealed record PersonKennzahlenDto(
    Guid KontoId,
    string Name,
    int Einsaetze,
    int Uebungen,
    double Sekunden,
    double? ReaktionMittel,
    double Meter,
    IReadOnlyList<AnzahlDto> Einrueckoptionen,
    int Suchgebiet = 0,
    int Fahrten = 0,
    double FahrtMeter = 0,
    double? EintreffMittel = null,
    double VorOrtSekunden = 0,
    double Wassersekunden = 0);

/// <summary>Abgeschlossene Wasserzeiten je Einsatz und Person (WZT-08); das Modul Sicherheit liefert sie.</summary>
public interface IWasserzeitsummen
{
    /// <summary>Sekunden je (Einsatz, Konto); mit <paramref name="kontoId"/> nur diese Person.</summary>
    Task<IReadOnlyDictionary<(Guid Einsatz, Guid Konto), double>> SekundenAsync(IReadOnlyCollection<Guid> einsatzIds, Guid? kontoId, CancellationToken ct);
}

/// <summary>Teilnahmen in einem Monat.</summary>
/// <param name="Monat">Jahr und Monat, z. B. 2026-11.</param>
/// <param name="Einsaetze">Teilnahmen an Einsätzen.</param>
/// <param name="Uebungen">Teilnahmen an Übungen.</param>
public sealed record MonatDto(string Monat, int Einsaetze, int Uebungen);

/// <summary>Statistik pro Person (LO-05) bzw. eigene Statistik (LO-06).</summary>
/// <param name="Personen">Kennzahlen je Person, nach Name.</param>
/// <param name="Monate">Teilnahmen pro Monat, aufsteigend und lückenlos.</param>
public sealed record PersonenstatistikDto(IReadOnlyList<PersonKennzahlenDto> Personen, IReadOnlyList<MonatDto> Monate);

/// <summary>Einstellung «Meine Einsätze» (LO-04, LO-12).</summary>
/// <param name="Art">aus, anonym oder vollstaendig.</param>
/// <param name="Knoepfe">Sichtbare Knöpfe: log, replay, aar, aar_word, aar_pdf.</param>
public sealed record EinsichtDto(string Art, IReadOnlyList<string> Knoepfe);

/// <summary>Eigener beendeter Einsatz unter «Meine Einsätze» (LO-04).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Typname">Typ beim Start.</param>
/// <param name="Typfarbe">Farbe beim Start.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarm.</param>
/// <param name="Beendet">Ende.</param>
/// <param name="Uebung">Aus einer Planung gestartet.</param>
/// <param name="Einrueckoption">Eigene Einrückoption.</param>
/// <param name="Sekunden">Eigene Einsatzzeit.</param>
/// <param name="Replay">Es gibt ein Replay.</param>
/// <param name="ReviewFreigegeben">Das After Action Review ist freigegeben (auch wenn es gesichert ist).</param>
/// <param name="ReviewGesichert">Es gibt das gesicherte PDF; nur mit dem Recht «Gesicherte After Action Reviews abrufen» (LO-14).</param>
public sealed record MeinEinsatzDto(
    Guid Id,
    string Typname,
    string Typfarbe,
    string Meldung,
    DateTimeOffset Alarmzeit,
    DateTimeOffset Beendet,
    bool Uebung,
    string Einrueckoption,
    double Sekunden,
    bool Replay,
    bool ReviewFreigegeben,
    bool ReviewGesichert);

/// <summary>«Meine Einsätze» (LO-04, LO-12): Einstellung und eigene beendete Einsätze.</summary>
/// <param name="Einsicht">Art und Knöpfe; bei «aus» bleibt die Liste leer.</param>
/// <param name="Einsaetze">Eigene beendete Einsätze, neuste zuerst.</param>
public sealed record MeineEinsaetzeDto(EinsichtDto Einsicht, IReadOnlyList<MeinEinsatzDto> Einsaetze);

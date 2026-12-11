namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Antwort im Einsatzfeedback.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name, Pseudonym oder «Rückmeldung n» (leer: das Web setzt die Nummer ein).</param>
/// <param name="Nummer">Laufnummer nach Eingang.</param>
/// <param name="Geaendert">Letzte Änderung.</param>
/// <param name="Werte">Werte je Fragekennung.</param>
public sealed record FeedbackantwortDto(Guid Id, string? Name, int Nummer, DateTimeOffset Geaendert, IReadOnlyDictionary<string, string> Werte);

/// <summary>Stand einer Anfrage (LO-17).</summary>
/// <param name="Erstellt">Angefordert.</param>
/// <param name="Von">Name der anfordernden Person; leer bei automatischer Anforderung.</param>
/// <param name="Bis">Frist.</param>
/// <param name="Mitteilung">Mitteilung an die Gefragten.</param>
/// <param name="Geschlossen">Abgeschlossen.</param>
/// <param name="Erinnert">Zuletzt erinnert.</param>
/// <param name="Offen">Antworten noch möglich.</param>
/// <param name="Gefragt">Anzahl Gefragte.</param>
/// <param name="Beantwortet">Anzahl Gefragte mit Antwort.</param>
/// <param name="Ausstehend">Namen der Gefragten ohne Antwort (leer bei anonymen Antworten).</param>
public sealed record FeedbackanfrageDto(
    DateTimeOffset Erstellt,
    string? Von,
    DateTimeOffset Bis,
    string? Mitteilung,
    DateTimeOffset? Geschlossen,
    DateTimeOffset? Erinnert,
    bool Offen,
    int Gefragt,
    int Beantwortet,
    IReadOnlyList<string> Ausstehend);

/// <summary>Einsatzfeedback eines Einsatzes im AAR-Arbeitsplatz (LO-17, LO-19).</summary>
/// <param name="An">Feedback eingeschaltet.</param>
/// <param name="Tage">Vorgabe der Frist.</param>
/// <param name="Anonym">Antworten ohne Namen.</param>
/// <param name="Felder">Fragen.</param>
/// <param name="Anfrage">Anfrage, falls schon angefordert.</param>
/// <param name="Antworten">Antworten.</param>
/// <param name="Personen">Teilnehmende, die gefragt werden können.</param>
/// <param name="DarfAnfordern">Recht «After Action Reviews erstellen», Review nicht freigegeben.</param>
public sealed record FeedbackDto(
    bool An,
    int Tage,
    bool Anonym,
    IReadOnlyList<ReviewfeldDto> Felder,
    FeedbackanfrageDto? Anfrage,
    IReadOnlyList<FeedbackantwortDto> Antworten,
    int Personen,
    bool DarfAnfordern);

/// <summary>Feedback anfordern oder erinnern.</summary>
/// <param name="Tage">Frist in Tagen; leer: Vorgabe der Einrichtung.</param>
/// <param name="Mitteilung">Mitteilung an die Gefragten.</param>
public sealed record FeedbackAnfordernDto(int? Tage, string? Mitteilung);

/// <summary>Ergebnis des Anforderns.</summary>
/// <param name="Benachrichtigt">Anzahl benachrichtigter Personen.</param>
/// <param name="Feedback">Neuer Stand.</param>
public sealed record FeedbackAngefordertDto(int Benachrichtigt, FeedbackDto Feedback);

/// <summary>Offene Anfrage an die angemeldete Person (Meine Einsätze).</summary>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="Typname">Typ.</param>
/// <param name="Typfarbe">Farbe des Typs.</param>
/// <param name="Meldung">Meldung, gemäss Einsicht anonym.</param>
/// <param name="Alarmzeit">Alarm.</param>
/// <param name="Bis">Frist.</param>
/// <param name="Mitteilung">Mitteilung.</param>
/// <param name="Beantwortet">Zeit der eigenen Antwort.</param>
/// <param name="Werte">Eigene Antwort.</param>
public sealed record MeinFeedbackDto(
    Guid EinsatzId,
    string Typname,
    string? Typfarbe,
    string Meldung,
    DateTimeOffset Alarmzeit,
    DateTimeOffset Bis,
    string? Mitteilung,
    DateTimeOffset? Beantwortet,
    IReadOnlyDictionary<string, string> Werte);

/// <summary>Offene Anfragen an die angemeldete Person samt Fragen (LO-17).</summary>
/// <param name="Einleitung">Text über den Fragen.</param>
/// <param name="Anonym">Antworten erscheinen ohne Namen.</param>
/// <param name="Felder">Fragen.</param>
/// <param name="Anfragen">Offene Anfragen, neuste zuerst.</param>
public sealed record MeineFeedbacksDto(string Einleitung, bool Anonym, IReadOnlyList<ReviewfeldDto> Felder, IReadOnlyList<MeinFeedbackDto> Anfragen);

/// <summary>Eigene Antwort speichern.</summary>
/// <param name="Werte">Werte je Fragekennung.</param>
public sealed record MeinFeedbackSpeichernDto(IReadOnlyDictionary<string, string?> Werte);

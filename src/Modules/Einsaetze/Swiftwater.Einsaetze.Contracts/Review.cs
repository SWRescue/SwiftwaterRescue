namespace Swiftwater.Einsaetze.Contracts;

/// <summary>Feld eines After Action Review.</summary>
/// <param name="Id">Kennung <c>f&lt;n&gt;</c>; leer für ein neues Feld.</param>
/// <param name="Art">head, text, area, date, time, number, select, check oder img.</param>
/// <param name="Bezeichnung">Frage oder Titel.</param>
/// <param name="Hinweis">Hinweis, nur im Formular.</param>
/// <param name="Optionen">Werte einer Auswahl.</param>
public sealed record ReviewfeldDto(string? Id, string Art, string Bezeichnung, string? Hinweis, IReadOnlyList<string>? Optionen);

/// <summary>Einrichtung des After Action Review (LO-13).</summary>
/// <param name="Titel">Titel der Dokumente.</param>
/// <param name="Organisation">Name der Organisation im Dokument.</param>
/// <param name="Logo">Logo als PNG- oder JPEG-Data-URL.</param>
/// <param name="Felder">Felder in ihrer Reihenfolge.</param>
/// <param name="Abschnitte">Abschnitte aus dem Einsatz: inc, people, res, ext, log.</param>
/// <param name="Downloads">Erlaubte Dokumente als <c>format:zustand</c> (docx/pdf × wip/rel/nr).</param>
/// <param name="Feedback">Einsatzfeedback (LO-18); fehlt es beim Speichern, bleibt es unverändert.</param>
public sealed record RevieweinrichtungDto(
    string Titel,
    string Organisation,
    string? Logo,
    IReadOnlyList<ReviewfeldDto> Felder,
    IReadOnlyList<string> Abschnitte,
    IReadOnlyList<string> Downloads,
    FeedbackeinrichtungDto? Feedback = null);

/// <summary>Einrichtung des Einsatzfeedbacks (LO-18).</summary>
/// <param name="An">Feedback möglich.</param>
/// <param name="Einleitung">Text über den Fragen.</param>
/// <param name="Tage">Frist in Tagen (1 bis 90).</param>
/// <param name="Anonym">Antworten in Review und Dokument ohne Namen.</param>
/// <param name="Typen">Einsatztypen, bei denen das Einsatzende das Feedback automatisch anfordert.</param>
/// <param name="Felder">Fragen (Kennung <c>q&lt;n&gt;</c>, leer für neue); Arten wie im Review ohne Bilder.</param>
public sealed record FeedbackeinrichtungDto(
    bool An,
    string Einleitung,
    int Tage,
    bool Anonym,
    IReadOnlyList<Guid> Typen,
    IReadOnlyList<ReviewfeldDto> Felder);

/// <summary>Bild eines Review ohne Inhalt.</summary>
/// <param name="Id">Kennung; Marke im Text <c>[Bild &lt;Id&gt;]</c>.</param>
/// <param name="FeldId">Feld (Bilder oder mehrzeiliger Text).</param>
/// <param name="Beschriftung">Beschriftung.</param>
/// <param name="Breite">Breite in Pixeln.</param>
/// <param name="Hoehe">Höhe in Pixeln.</param>
public sealed record ReviewbildDto(Guid Id, string FeldId, string? Beschriftung, int Breite, int Hoehe);

/// <summary>Einsatzkraft im Review.</summary>
/// <param name="Name">Name oder Pseudonym.</param>
/// <param name="Einrueckoption">Zuletzt gewählte Einrückoption.</param>
/// <param name="Angenommen">Erster Eintritt.</param>
/// <param name="Sekunden">Einsatzzeit.</param>
public sealed record ReviewpersonDto(string Name, string Einrueckoption, DateTimeOffset Angenommen, double Sekunden);

/// <summary>Rettling oder Externe im Review.</summary>
/// <param name="Name">Name oder Pseudonym.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Zeit">Gerettet (nur Rettlinge).</param>
public sealed record RevieweintragDto(string Name, string? Beschreibung, DateTimeOffset? Zeit);

/// <summary>After Action Review eines beendeten Einsatzes mit Einsatzdaten (LO-13).</summary>
/// <param name="EinsatzId">Einsatz.</param>
/// <param name="Typname">Typ beim Start.</param>
/// <param name="Meldung">Meldung.</param>
/// <param name="Alarmzeit">Alarm.</param>
/// <param name="Beendet">Ende.</param>
/// <param name="Uebung">Übung.</param>
/// <param name="Einrichtung">Einrichtung.</param>
/// <param name="Vorhanden">Es wurde schon etwas erfasst.</param>
/// <param name="Status">0 in Arbeit, 1 freigegeben, 2 nicht relevant.</param>
/// <param name="Werte">Werte je Feldkennung.</param>
/// <param name="Geaendert">Letzte Änderung.</param>
/// <param name="GeaendertVon">Name der Person der letzten Änderung.</param>
/// <param name="Freigegeben">Freigabe.</param>
/// <param name="FreigegebenVon">Name der freigebenden Person.</param>
/// <param name="Bilder">Bilder ohne Inhalt.</param>
/// <param name="Einsatzkraefte">Einsatzkräfte.</param>
/// <param name="Rettlinge">Rettlinge.</param>
/// <param name="Externe">Externe.</param>
/// <param name="Feedback">Antworten des Einsatzfeedbacks; Fragen in <c>Einrichtung.Feedback</c>.</param>
/// <param name="Tabellen">Zusätzliche Tabellen (Wasserzeiten, Checklisten und Mängel).</param>
/// <param name="DarfBearbeiten">Recht «After Action Reviews erstellen» und nicht freigegeben.</param>
/// <param name="DarfFreigeben">Recht «After Action Reviews freigeben».</param>
public sealed record ReviewDto(
    Guid EinsatzId,
    string Typname,
    string Meldung,
    DateTimeOffset Alarmzeit,
    DateTimeOffset Beendet,
    bool Uebung,
    RevieweinrichtungDto Einrichtung,
    bool Vorhanden,
    int Status,
    IReadOnlyDictionary<string, string> Werte,
    DateTimeOffset? Geaendert,
    string? GeaendertVon,
    DateTimeOffset? Freigegeben,
    string? FreigegebenVon,
    IReadOnlyList<ReviewbildDto> Bilder,
    IReadOnlyList<ReviewpersonDto> Einsatzkraefte,
    IReadOnlyList<RevieweintragDto> Rettlinge,
    IReadOnlyList<RevieweintragDto> Externe,
    IReadOnlyList<FeedbackantwortDto> Feedback,
    IReadOnlyList<ReviewtabelleDto> Tabellen,
    bool DarfBearbeiten,
    bool DarfFreigeben);

/// <summary>Werte speichern; mit <paramref name="Freigeben"/> zugleich freigeben (Recht «freigeben»).</summary>
/// <param name="Werte">Werte je Feldkennung; leer entfernt den Wert.</param>
/// <param name="Freigeben">Speichern und freigeben.</param>
public sealed record ReviewSpeichernDto(IReadOnlyDictionary<string, string?> Werte, bool Freigeben);

/// <summary>Zustand setzen.</summary>
/// <param name="Status">0 in Arbeit, 1 freigegeben, 2 nicht relevant.</param>
public sealed record ReviewStatusDto(int Status);

/// <summary>Bild hinzufügen.</summary>
/// <param name="FeldId">Feld.</param>
/// <param name="Daten">PNG- oder JPEG-Data-URL.</param>
/// <param name="Beschriftung">Beschriftung.</param>
public sealed record ReviewbildNeuDto(string FeldId, string Daten, string? Beschriftung);

/// <summary>Beschriftung ändern.</summary>
/// <param name="Beschriftung">Beschriftung.</param>
public sealed record ReviewbildBeschriftungDto(string? Beschriftung);

/// <summary>Zelle einer zusätzlichen Review-Tabelle (LO-13).</summary>
/// <param name="Text">Text; mit <paramref name="Schluessel"/> ein Übersetzungsschlüssel.</param>
/// <param name="Person">Konto; der Server ersetzt es durch den (anonymisierten) Namen.</param>
/// <param name="Zeit">Zeitpunkt.</param>
/// <param name="Sekunden">Dauer.</param>
/// <param name="Schluessel">Text ist ein Übersetzungsschlüssel.</param>
/// <param name="Freitext">Freitext, der bei der Anonymisierung bereinigt wird.</param>
public sealed record ReviewzelleDto(
    string? Text = null,
    Guid? Person = null,
    DateTimeOffset? Zeit = null,
    double? Sekunden = null,
    bool Schluessel = false,
    bool Freitext = false);

/// <summary>Zusätzliche Tabelle des Review aus einem anderen Modul (Wasserzeiten, Checklisten).</summary>
/// <param name="Abschnitt">Abschnitt (<c>wt</c>, <c>chk</c>).</param>
/// <param name="Titel">Übersetzungsschlüssel des Titels.</param>
/// <param name="Spalten">Übersetzungsschlüssel der Spalten.</param>
/// <param name="Zeilen">Zeilen.</param>
public sealed record ReviewtabelleDto(
    string Abschnitt,
    string Titel,
    IReadOnlyList<string> Spalten,
    IReadOnlyList<IReadOnlyList<ReviewzelleDto>> Zeilen);

/// <summary>Liefert Tabellen für ein Review; umgesetzt in anderen Modulen.</summary>
public interface IReviewquelle
{
    /// <summary>Abschnitt, zu dem die Tabellen gehören.</summary>
    string Abschnitt { get; }

    Task<IReadOnlyList<ReviewtabelleDto>> TabellenAsync(Guid einsatzId, CancellationToken ct);
}

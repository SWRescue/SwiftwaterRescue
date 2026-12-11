namespace Swiftwater.Assistent.Contracts;

/// <summary>Freigabe einer Funktion für eine Rolle in einem Bereich (AI-04).</summary>
/// <param name="Rolle"><c>u:&lt;Benutzerrolle&gt;</c> oder <c>r:&lt;Spezialrolle&gt;</c>.</param>
/// <param name="Funktion">Funktion.</param>
/// <param name="Bereich">Einsatztyp-Kennung oder «adm».</param>
/// <param name="Modus">Modus.</param>
public sealed record AssistentfreigabeDto(string Rolle, string Funktion, string Bereich, Assistentmodus Modus);

/// <summary>Datenschutz eines Einsatztyps (AI-05); fehlt er, gilt beides.</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="NamenErsetzen">Namen vor dem Senden durch Bezeichnungen ersetzen.</param>
/// <param name="KoordinatenRunden">Koordinaten auf drei Nachkommastellen runden.</param>
public sealed record AssistentdatenschutzDto(Guid EinsatztypId, bool NamenErsetzen, bool KoordinatenRunden);

/// <summary>Einstellungen des AI-Assistenten (AI-01, AI-06). Der Schlüssel geht nie an Geräte.</summary>
/// <param name="Aktiv">Eingeschaltet.</param>
/// <param name="Anbieter">«openai» (Chat Completions, auch Mistral, Ollama) oder «anthropic» (Messages-API).</param>
/// <param name="BasisUrl">Basis-URL der Schnittstelle.</param>
/// <param name="Modell">Modell.</param>
/// <param name="SchluesselGesetzt">Ein Schlüssel ist gespeichert.</param>
/// <param name="WartezeitS">Wartezeit in Sekunden (5 bis 180).</param>
/// <param name="Antwortlaenge">Höchstens so viele Tokens je Antwort (100 bis 8000).</param>
/// <param name="ProTag">Anfragen pro Tag gesamt, 0 = unbegrenzt.</param>
/// <param name="ProPersonTag">Anfragen pro Tag je Person, 0 = unbegrenzt.</param>
/// <param name="Bereit">Eingerichtet und eingeschaltet.</param>
public sealed record AssistenteinstellungenDto(
    bool Aktiv,
    string Anbieter,
    string BasisUrl,
    string Modell,
    bool SchluesselGesetzt,
    int WartezeitS,
    int Antwortlaenge,
    int ProTag,
    int ProPersonTag,
    bool Bereit);

/// <summary>Rolle in der Freigabe.</summary>
/// <param name="Id"><c>u:&lt;id&gt;</c> oder <c>r:&lt;id&gt;</c>.</param>
/// <param name="Name">Name.</param>
/// <param name="Spezialrolle">Spezialrolle im Einsatz (gilt nur mit Teilnahme).</param>
public sealed record AssistentrolleDto(string Id, string Name, bool Spezialrolle);

/// <summary>Einsatztyp in der Freigabe.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
public sealed record AssistenttypDto(Guid Id, string Name);

/// <summary>Alles für die Verwaltung des Assistenten.</summary>
/// <param name="Einstellungen">Einstellungen.</param>
/// <param name="Freigaben">Gespeicherte Freigaben; leer = Standard.</param>
/// <param name="Standard">Es gilt der Standard (Systemadministration überall «Auf Abruf»).</param>
/// <param name="Datenschutz">Datenschutz je Einsatztyp.</param>
/// <param name="Rollen">Benutzerrollen und Spezialrollen.</param>
/// <param name="Typen">Einsatztypen.</param>
public sealed record AssistentVerwaltungDto(
    AssistenteinstellungenDto Einstellungen,
    IReadOnlyList<AssistentfreigabeDto> Freigaben,
    bool Standard,
    IReadOnlyList<AssistentdatenschutzDto> Datenschutz,
    IReadOnlyList<AssistentrolleDto> Rollen,
    IReadOnlyList<AssistenttypDto> Typen);

/// <summary>Einstellungen speichern.</summary>
/// <param name="Aktiv">Eingeschaltet.</param>
/// <param name="Anbieter">«openai» oder «anthropic».</param>
/// <param name="BasisUrl">Basis-URL.</param>
/// <param name="Modell">Modell.</param>
/// <param name="Schluessel">Neuer Schlüssel; leer = behalten, «-» = entfernen.</param>
/// <param name="WartezeitS">Wartezeit in Sekunden.</param>
/// <param name="Antwortlaenge">Antwortlänge in Tokens.</param>
/// <param name="ProTag">Anfragen pro Tag gesamt.</param>
/// <param name="ProPersonTag">Anfragen pro Tag je Person.</param>
/// <param name="Freigaben">Freigaben; leer = Standard.</param>
/// <param name="Datenschutz">Datenschutz je Einsatztyp.</param>
public sealed record AssistentSpeichernDto(
    bool Aktiv,
    string Anbieter,
    string? BasisUrl,
    string? Modell,
    string? Schluessel,
    int WartezeitS,
    int Antwortlaenge,
    int ProTag,
    int ProPersonTag,
    IReadOnlyList<AssistentfreigabeDto> Freigaben,
    IReadOnlyList<AssistentdatenschutzDto> Datenschutz);

/// <summary>Ergebnis des Verbindungstests.</summary>
/// <param name="Ok">Der Anbieter hat geantwortet.</param>
/// <param name="Fehler">Fehlercode, z. B. «assistent.anmeldung».</param>
/// <param name="Millisekunden">Dauer.</param>
public sealed record AssistenttestDto(bool Ok, string? Fehler, long Millisekunden);

/// <summary>Verbrauch einer Funktion.</summary>
/// <param name="Funktion">Funktion.</param>
/// <param name="Heute">Anfragen heute.</param>
/// <param name="Tage30">Anfragen in 30 Tagen.</param>
/// <param name="Fehlgeschlagen30">Davon fehlgeschlagen.</param>
/// <param name="Tokens30">Tokens (Eingabe und Antwort) in 30 Tagen.</param>
public sealed record AssistentverbrauchZeileDto(string Funktion, int Heute, int Tage30, int Fehlgeschlagen30, long Tokens30);

/// <summary>Anfragen einer Person.</summary>
/// <param name="Name">Name.</param>
/// <param name="Heute">Anfragen heute.</param>
/// <param name="Tage30">Anfragen in 30 Tagen.</param>
public sealed record AssistentpersonDto(string Name, int Heute, int Tage30);

/// <summary>Verbrauchsübersicht (AI-06).</summary>
/// <param name="Heute">Anfragen heute gesamt.</param>
/// <param name="ProTag">Grenze pro Tag.</param>
/// <param name="Funktionen">Je Funktion.</param>
/// <param name="Personen">Je Person, meiste zuerst.</param>
public sealed record AssistentverbrauchDto(int Heute, int ProTag, IReadOnlyList<AssistentverbrauchZeileDto> Funktionen, IReadOnlyList<AssistentpersonDto> Personen);

/// <summary>Modi der Person (AI-04).</summary>
/// <param name="Bereit">Assistent eingerichtet.</param>
/// <param name="Modi">Geltender Modus je Funktion im angefragten Bereich (mit Spezialrolle und eigener Wahl).</param>
/// <param name="Hoechst">Höchster freigegebener Modus je Funktion über alle Bereiche (für das Profil).</param>
/// <param name="Wahl">Eigene Wahl je Funktion; fehlt = höchster.</param>
public sealed record AssistentModiDto(
    bool Bereit,
    IReadOnlyDictionary<string, Assistentmodus> Modi,
    IReadOnlyDictionary<string, Assistentmodus> Hoechst,
    IReadOnlyDictionary<string, Assistentmodus> Wahl);

/// <summary>Eigene Wahl je Funktion (höchstens der freigegebene Modus).</summary>
/// <param name="Wahl">Modus je Funktion.</param>
public sealed record AssistentWahlDto(IReadOnlyDictionary<string, Assistentmodus> Wahl);

/// <summary>Frühere Frage im Fenster mit Antwort (AI-08).</summary>
/// <param name="Frage">Frage.</param>
/// <param name="Antwort">Antwort.</param>
public sealed record AssistentverlaufDto(string Frage, string Antwort);

/// <summary>Auftrag an den Assistenten (AI-03, AI-08).</summary>
/// <param name="Funktion">Funktion; «chat» für eine freie Frage.</param>
/// <param name="EinsatzId">Einsatz der Ansicht.</param>
/// <param name="Meine">Ansicht «Meine Einsätze».</param>
/// <param name="Wunsch">Zusätzlicher Wunsch zur festen Aufgabe.</param>
/// <param name="Frage">Freie Frage (nur «chat»).</param>
/// <param name="Ueber">Funktion, deren Daten mit einer freien Frage mitgehen; leer = ohne Daten.</param>
/// <param name="Verlauf">Frühere Fragen im Fenster (höchstens 10).</param>
/// <param name="Begleitend">Automatisch beim Öffnen; verlangt den Modus «Begleitend».</param>
/// <param name="Sprache">Sprache der Antwort (de, en, fr, it).</param>
public sealed record AssistentAnfrageDto(
    string Funktion,
    Guid? EinsatzId,
    bool Meine,
    string? Wunsch,
    string? Frage,
    string? Ueber,
    IReadOnlyList<AssistentverlaufDto>? Verlauf,
    bool Begleitend,
    string? Sprache = null);

/// <summary>Vorschlag des Assistenten; gilt erst mit «Übernehmen» (AI-03).</summary>
/// <param name="Text">Antwort.</param>
/// <param name="Felder">Entwürfe je Feldkennung (nur After Action Review, wenn auswertbar).</param>
/// <param name="Anonymisiert">Namen wurden vor dem Senden ersetzt.</param>
/// <param name="Modell">Modell.</param>
public sealed record AssistentAntwortDto(string Text, IReadOnlyDictionary<string, string>? Felder, bool Anonymisiert, string Modell);

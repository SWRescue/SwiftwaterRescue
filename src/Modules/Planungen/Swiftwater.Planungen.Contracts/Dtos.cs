namespace Swiftwater.Planungen.Contracts;

/// <summary>Planung (vorbereitete Übung) anlegen oder ändern (UE-01, UE-07, UE-08, UE-09).</summary>
/// <param name="Titel">Titel (1–100 Zeichen).</param>
/// <param name="Meldung">Aufgebotsmeldung beim Start (1–500 Zeichen).</param>
/// <param name="EinsatztypId">Einsatztyp mit «Planungen erlaubt».</param>
/// <param name="Uebungsleitung">Personen der Übungsleitung (1–20).</param>
/// <param name="Gruppen">Aufgebotene Einsatzgruppen.</param>
/// <param name="Personen">Aufgebotene Einzelpersonen.</param>
/// <param name="Alle">Alle beim Typ aufbietbaren Gruppen aufbieten.</param>
/// <param name="ImPlan">Im Übungsplan zeigen.</param>
/// <param name="Beginn">Beginn (Pflicht im Übungsplan).</param>
/// <param name="Ende">Ende oder leer.</param>
/// <param name="Ort">Ort oder leer.</param>
/// <param name="Angaben">Weitere Angaben oder leer.</param>
/// <param name="AnmeldungAn">Anmeldung eingeschaltet (braucht den Übungsplan).</param>
/// <param name="AnmeldungFuerAlle">Alle dürfen sich anmelden, sonst nur die Gruppen.</param>
/// <param name="AnmeldungGruppen">Gruppen für die Anmeldung.</param>
/// <param name="Anmeldeschluss">Schluss oder leer = bis zum Start.</param>
/// <param name="AngemeldeteAufbieten">Beim Start die Angemeldeten alarmieren.</param>
/// <param name="Partner">Gemeinsame Übung: Gruppen und Übungsleitung der Partnerorganisationen (PO-10).</param>
public sealed record PlanungAnfrage(
    string? Titel,
    string? Meldung,
    Guid EinsatztypId,
    IReadOnlyList<Guid>? Uebungsleitung,
    IReadOnlyList<Guid>? Gruppen,
    IReadOnlyList<Guid>? Personen,
    bool Alle,
    bool ImPlan,
    DateTimeOffset? Beginn,
    DateTimeOffset? Ende,
    string? Ort,
    string? Angaben,
    bool AnmeldungAn,
    bool AnmeldungFuerAlle,
    IReadOnlyList<Guid>? AnmeldungGruppen,
    DateTimeOffset? Anmeldeschluss,
    bool AngemeldeteAufbieten,
    IReadOnlyList<PlanungPartnerDto>? Partner = null);

/// <summary>Partnerorganisation einer gemeinsamen Übung (PO-10).</summary>
/// <param name="PartnerId">Partnerorganisation.</param>
/// <param name="Gruppen">Aufgebotene Einsatzgruppen beim Partner.</param>
/// <param name="Leitung">Personen des Partners in der Übungsleitung (ohne Alarm).</param>
public sealed record PlanungPartnerDto(Guid PartnerId, IReadOnlyList<Guid> Gruppen, IReadOnlyList<Guid> Leitung);

/// <summary>Gemeinsame Übung einer Partnerorganisation, in der die Person zur Übungsleitung gehört (PO-10, nur lesend).</summary>
/// <param name="Organisation">Partnerorganisation, die die Übung vorbereitet.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Meldung">Aufgebotsmeldung.</param>
/// <param name="Typname">Einsatztyp beim Partner.</param>
/// <param name="Beginn">Beginn oder leer.</param>
/// <param name="Ende">Ende oder leer.</param>
/// <param name="Ort">Ort oder leer.</param>
/// <param name="Angaben">Weitere Angaben oder leer.</param>
/// <param name="Gestartet">Gestartet am oder leer.</param>
public sealed record PartnerplanungDto(string Organisation, string Titel, string Meldung, string Typname, DateTimeOffset? Beginn, DateTimeOffset? Ende, string? Ort, string? Angaben, DateTimeOffset? Gestartet);

/// <summary>Antwort einer Person.</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Name">Anzeigename.</param>
/// <param name="Teilnahme">Nimmt teil.</param>
/// <param name="Bemerkung">Bemerkung oder leer.</param>
/// <param name="Zeit">Zeit der Antwort.</param>
public sealed record PlanungsanmeldungDto(Guid KontoId, string Name, bool Teilnahme, string? Bemerkung, DateTimeOffset Zeit);

/// <summary>Planung in der Verwaltung.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Daten">Angaben wie im Formular.</param>
/// <param name="Typname">Name des Einsatztyps.</param>
/// <param name="EinsatzId">Einsatz der Durchführung oder leer.</param>
/// <param name="Gestartet">Startzeit oder leer.</param>
/// <param name="Laeuft">Der Einsatz läuft.</param>
/// <param name="Anmeldungen">Antworten mit Namen.</param>
public sealed record PlanungDto(Guid Id, PlanungAnfrage Daten, string Typname, Guid? EinsatzId, DateTimeOffset? Gestartet, bool Laeuft, IReadOnlyList<PlanungsanmeldungDto> Anmeldungen);

/// <summary>Planung, die die Person als Übungsleitung starten kann.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Meldung">Aufgebotsmeldung.</param>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Typfarbe">Farbe des Typs.</param>
/// <param name="Beginn">Geplanter Beginn oder leer.</param>
public sealed record StartbarePlanungDto(Guid Id, string Titel, string Meldung, string Typname, string Typfarbe, DateTimeOffset? Beginn);

/// <summary>Stand der Anmeldung aus Sicht der Person.</summary>
/// <param name="Offen">Anmelden ist möglich.</param>
/// <param name="Darf">Die Person darf sich anmelden.</param>
/// <param name="Schluss">Anmeldeschluss oder leer.</param>
/// <param name="Meine">Eigene Antwort: teil, nicht teil oder leer.</param>
/// <param name="MeineBemerkung">Eigene Bemerkung.</param>
/// <param name="Ja">Anzahl Zusagen.</param>
/// <param name="Nein">Anzahl Absagen.</param>
/// <param name="Liste">Antworten mit Namen; nur für Übungsleitung und Recht «Übungen vorbereiten».</param>
public sealed record AnmeldestandDto(bool Offen, bool Darf, DateTimeOffset? Schluss, bool? Meine, string? MeineBemerkung, int Ja, int Nein, IReadOnlyList<PlanungsanmeldungDto>? Liste);

/// <summary>Eintrag im Übungsplan (UE-07), ohne Aufgebotsmeldung.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Typfarbe">Farbe des Typs.</param>
/// <param name="Beginn">Beginn.</param>
/// <param name="Ende">Ende oder leer.</param>
/// <param name="Ort">Ort.</param>
/// <param name="Angaben">Angaben.</param>
/// <param name="Laeuft">Gestartet und läuft.</param>
/// <param name="EinsatzId">Einsatz, solange er läuft.</param>
/// <param name="Anmeldung">Anmeldung oder leer, wenn ausgeschaltet.</param>
public sealed record PlaneintragDto(Guid Id, string Titel, string Typname, string Typfarbe, DateTimeOffset Beginn, DateTimeOffset? Ende, string? Ort, string? Angaben, bool Laeuft, Guid? EinsatzId, AnmeldestandDto? Anmeldung);

/// <summary>Planungen für die Einsatz-App: startbare (als Übungsleitung) und der Übungsplan.</summary>
/// <param name="Startbar">Startbare Planungen.</param>
/// <param name="Plan">Übungsplan nach Beginn.</param>
public sealed record MeinePlanungenDto(IReadOnlyList<StartbarePlanungDto> Startbar, IReadOnlyList<PlaneintragDto> Plan);

/// <summary>Anmelden, abmelden oder zurückziehen.</summary>
/// <param name="Teilnahme">true = nehme teil, false = nehme nicht teil, leer = Antwort zurückziehen.</param>
/// <param name="Bemerkung">Bemerkung (höchstens 200 Zeichen).</param>
public sealed record PlanungsanmeldungAnfrage(bool? Teilnahme, string? Bemerkung);

/// <summary>Gestartete Planung.</summary>
/// <param name="EinsatzId">Neuer Einsatz.</param>
public sealed record PlanungGestartetDto(Guid EinsatzId);

/// <summary>Wählbarer Eintrag im Formular einer Planung.</summary>
/// <param name="Id">Kennung (Einsatztyp, Gruppe oder Konto).</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe oder leer.</param>
public sealed record PlanungswahlDto(Guid Id, string Name, string? Farbe);

/// <summary>Auswahl für das Formular: Einsatztypen mit «Planungen erlaubt», aktive Gruppen, aktive und eingeladene Personen.</summary>
/// <param name="Typen">Einsatztypen.</param>
/// <param name="Gruppen">Einsatzgruppen.</param>
/// <param name="Personen">Personen.</param>
/// <param name="Spezialrollen">Aktive Spezialrollen (externe Einsatzkräfte der Übungselemente).</param>
/// <param name="Vorlagen">Aktive Vorlagen für Externe.</param>
public sealed record PlanungsauswahlDto(
    IReadOnlyList<PlanungswahlDto> Typen,
    IReadOnlyList<PlanungswahlDto> Gruppen,
    IReadOnlyList<PlanungswahlDto> Personen,
    IReadOnlyList<PlanungswahlDto> Spezialrollen,
    IReadOnlyList<PlanungswahlDto> Vorlagen);

/// <summary>Übungselement anlegen oder ändern (UE-02, UE-03).</summary>
/// <param name="Art">pls, rettling, sichtung, extern oder extern_weg.</param>
/// <param name="Breite">Standort (bei extern_weg leer).</param>
/// <param name="Laenge">Standort.</param>
/// <param name="Vorlauf">PLS-Zeitpunkt in Minuten vor der Freigabe; leer = bei der Freigabe angeben.</param>
/// <param name="Automatisch">Automatische Freigabe Minuten nach dem Start; leer = von Hand.</param>
/// <param name="Meldung">Meldung an alle bei der Freigabe (höchstens 500 Zeichen).</param>
/// <param name="BezugId">Sichtung: Element «rettling» (leer = neuer Rettling); extern_weg: Element «extern».</param>
/// <param name="Name">Name des Rettlings bzw. der externen Einsatzkraft.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Kuerzel">Kürzel der externen Einsatzkraft.</param>
/// <param name="Farbe">Farbe der externen Einsatzkraft (#rrggbb).</param>
/// <param name="SpezialrolleId">Spezialrolle der externen Einsatzkraft.</param>
/// <param name="VorlageId">Vorlage der externen Einsatzkraft.</param>
public sealed record UebungselementAnfrage(
    string Art,
    double? Breite,
    double? Laenge,
    int? Vorlauf,
    int? Automatisch,
    string? Meldung,
    Guid? BezugId,
    string? Name,
    string? Beschreibung,
    string? Kuerzel,
    string? Farbe,
    Guid? SpezialrolleId,
    Guid? VorlageId);

/// <summary>Ein Übungselement.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Daten">Angaben.</param>
/// <param name="Freigegeben">Zeitpunkt der Freigabe oder leer.</param>
/// <param name="Referenziert">Andere Elemente beziehen sich darauf (Art fest, nicht löschbar).</param>
public sealed record UebungselementDto(Guid Id, UebungselementAnfrage Daten, DateTimeOffset? Freigegeben, bool Referenziert);

/// <summary>Übung im laufenden Einsatz; die Elemente sieht nur die Übungsleitung.</summary>
/// <param name="Uebung">Der Einsatz ist aus einer Planung gestartet.</param>
/// <param name="Leitung">Die Person gehört zur Übungsleitung.</param>
/// <param name="PlanungId">Planung oder leer.</param>
/// <param name="Titel">Titel der Planung (nur Übungsleitung).</param>
/// <param name="Start">Start der Übung (nur Übungsleitung).</param>
/// <param name="Elemente">Elemente (nur Übungsleitung).</param>
public sealed record UebungsstandDto(bool Uebung, bool Leitung, Guid? PlanungId, string? Titel, DateTimeOffset? Start, IReadOnlyList<UebungselementDto> Elemente);

/// <summary>Element freigeben (UE-03); ohne vorbereiteten PLS-Zeitpunkt gilt die Angabe hier, sonst jetzt.</summary>
/// <param name="MinutenVorher">PLS-Zeitpunkt in Minuten vor jetzt.</param>
/// <param name="Zeit">PLS-Zeitpunkt als Uhrzeit (geht den Minuten vor).</param>
public sealed record ElementfreigabeAnfrage(int? MinutenVorher, DateTimeOffset? Zeit);

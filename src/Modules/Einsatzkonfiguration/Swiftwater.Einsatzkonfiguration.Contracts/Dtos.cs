namespace Swiftwater.Einsatzkonfiguration.Contracts;

/// <summary>Einsatztyp (EI-03, FU-03). Kategorie: «Primaer», «Sekundaer», «FreiesEreignis»; Stufen: «Kritisch», «Hoch», «Normal», «Leise», «Keine»; Bezug: «Kein», «Optional», «Pflicht».</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Alarmstufe">Stufe des Alarms beim Start.</param>
/// <param name="StufeNachrichten">Eingestellte Stufe neuer Nachrichten; leer = abgeleitet.</param>
/// <param name="StufeEnde">Eingestellte Stufe der Meldung «Einsatz beendet»; leer = abgeleitet.</param>
/// <param name="WirksameStufeNachrichten">Stufe neuer Nachrichten, wie sie gilt.</param>
/// <param name="WirksameStufeEnde">Stufe «Einsatz beendet», wie sie gilt.</param>
/// <param name="UebungsmodusKritisch">Im Übungsmodus trotzdem kritisch alarmieren.</param>
/// <param name="Aufzeichnung">Vorauswahl «Aufzeichnen».</param>
/// <param name="Helikopter">Vorauswahl «Helikopter anzeigen».</param>
/// <param name="Einzelpersonen">Einzelne Personen aufbietbar.</param>
/// <param name="FuerAlleSichtbar">Für alle Mitglieder der zugelassenen Gruppen sichtbar.</param>
/// <param name="Planungen">Übung mit vorbereiteten Planungen.</param>
/// <param name="Bezug">Bezug auf einen früheren Einsatz.</param>
/// <param name="Ton">Eigener Ton; leer = Vorgabe der Organisation.</param>
/// <param name="WirksamerTon">Ton, wie er gilt.</param>
/// <param name="FunktionenAus">Ausgeschaltete Funktionen.</param>
/// <param name="GruppenAus">Nicht aufbietbare Einsatzgruppen.</param>
/// <param name="GruppenVorauswahl">Vorausgewählte Einsatzgruppen.</param>
/// <param name="Startrollen">Benutzerrollen, die den Typ starten dürfen.</param>
/// <param name="Reihenfolge">Position in Listen.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record EinsatztypDto(
    Guid Id,
    string Name,
    string Farbe,
    string Kategorie,
    string Alarmstufe,
    string? StufeNachrichten,
    string? StufeEnde,
    string WirksameStufeNachrichten,
    string WirksameStufeEnde,
    bool UebungsmodusKritisch,
    bool Aufzeichnung,
    bool Helikopter,
    bool Einzelpersonen,
    bool FuerAlleSichtbar,
    bool Planungen,
    string Bezug,
    string? Ton,
    string WirksamerTon,
    IReadOnlyList<string> FunktionenAus,
    IReadOnlyList<Guid> GruppenAus,
    IReadOnlyList<Guid> GruppenVorauswahl,
    IReadOnlyList<Guid> Startrollen,
    int Reihenfolge,
    bool Aktiv);

/// <summary>Einsatztyp anlegen oder ändern; Werte wie in <see cref="EinsatztypDto"/>.</summary>
/// <param name="Name">Name, höchstens 60 Zeichen.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Alarmstufe">Alarmstufe (Sekundäreinsatz: immer «Keine»).</param>
/// <param name="StufeNachrichten">Stufe neuer Nachrichten; leer = abgeleitet.</param>
/// <param name="StufeEnde">Stufe «Einsatz beendet»; leer = abgeleitet.</param>
/// <param name="UebungsmodusKritisch">Im Übungsmodus kritisch.</param>
/// <param name="Aufzeichnung">Vorauswahl «Aufzeichnen».</param>
/// <param name="Helikopter">Vorauswahl «Helikopter».</param>
/// <param name="Einzelpersonen">Einzelpersonen aufbietbar.</param>
/// <param name="FuerAlleSichtbar">Für alle sichtbar.</param>
/// <param name="Planungen">Übung mit Planungen.</param>
/// <param name="Bezug">Bezug (Primäreinsatz: immer «Kein»).</param>
/// <param name="Ton">Eigener Ton oder leer.</param>
/// <param name="FunktionenAus">Ausgeschaltete Funktionen.</param>
/// <param name="GruppenAus">Nicht aufbietbare Gruppen.</param>
/// <param name="GruppenVorauswahl">Vorausgewählte Gruppen.</param>
/// <param name="Startrollen">Benutzerrollen mit Startrecht.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="VorlageId">Nur beim Anlegen: Funktionen, Ton und Gruppen dieses Typs übernehmen, Felder der Anfrage gehen vor.</param>
public sealed record EinsatztypSpeichernAnfrage(
    string Name,
    string Farbe,
    string Kategorie,
    string Alarmstufe,
    string? StufeNachrichten,
    string? StufeEnde,
    bool UebungsmodusKritisch,
    bool Aufzeichnung,
    bool Helikopter,
    bool Einzelpersonen,
    bool FuerAlleSichtbar,
    bool Planungen,
    string Bezug,
    string? Ton,
    IReadOnlyList<string>? FunktionenAus,
    IReadOnlyList<Guid>? GruppenAus,
    IReadOnlyList<Guid>? GruppenVorauswahl,
    IReadOnlyList<Guid>? Startrollen,
    bool Aktiv,
    Guid? VorlageId);

/// <summary>Neue Reihenfolge der Einsatztypen.</summary>
/// <param name="Ids">Alle Einsatztypen in der gewünschten Reihenfolge.</param>
public sealed record ReihenfolgeAnfrage(IReadOnlyList<Guid> Ids);

/// <summary>Einrückoption (EI-05).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Code">Stabiler Schlüssel.</param>
/// <param name="Name">Name.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="StandortTeilen">Teilt den Standort.</param>
/// <param name="Leitungsrechte">Erhält die Rechte der Einsatzleitung.</param>
/// <param name="Zaehlt">Zählt in der Zahl der Einsatzkräfte.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record EinrueckoptionDto(Guid Id, string Code, string Name, string Kategorie, bool StandortTeilen, bool Leitungsrechte, bool Zaehlt, bool Aktiv);

/// <summary>Einrückoption anlegen oder ändern.</summary>
/// <param name="Name">Name, höchstens 60 Zeichen.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="StandortTeilen">Teilt den Standort.</param>
/// <param name="Leitungsrechte">Leitungsrechte.</param>
/// <param name="Zaehlt">Zählt.</param>
/// <param name="Aktiv">Aktiv (beim Anlegen immer).</param>
public sealed record EinrueckoptionSpeichernAnfrage(string Name, string Kategorie, bool StandortTeilen, bool Leitungsrechte, bool Zaehlt, bool Aktiv);

/// <summary>Spezialrolle im Einsatz (EI-09, KO-11).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Leitung">Rechte der Einsatzleitung.</param>
/// <param name="Posten">Gilt als Posten.</param>
/// <param name="NachrichtenSenden">Darf Nachrichten senden.</param>
/// <param name="FunkSenden">Darf im Funk sprechen.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record SpezialrolleDto(Guid Id, string Name, string Farbe, string Kategorie, bool Leitung, bool Posten, bool NachrichtenSenden, bool FunkSenden, bool Aktiv);

/// <summary>Spezialrolle anlegen oder ändern.</summary>
/// <param name="Name">Name, höchstens 60 Zeichen.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="Leitung">Leitung.</param>
/// <param name="Posten">Posten.</param>
/// <param name="NachrichtenSenden">Nachrichten senden.</param>
/// <param name="FunkSenden">Im Funk sprechen.</param>
/// <param name="Aktiv">Aktiv (beim Anlegen immer).</param>
public sealed record SpezialrolleSpeichernAnfrage(string Name, string Farbe, string Kategorie, bool Leitung, bool Posten, bool NachrichtenSenden, bool FunkSenden, bool Aktiv);

/// <summary>Vorlage für eine externe Einsatzkraft (EX-02).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="SpezialrolleId">Spezialrolle.</param>
/// <param name="Kuerzel">Kürzel im Kartensymbol.</param>
/// <param name="Farbe">Farbe als #rrggbb.</param>
/// <param name="Breite">Breitengrad eines festen Standorts.</param>
/// <param name="Laenge">Längengrad eines festen Standorts.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record VorlageExterneDto(Guid Id, string Name, string? Beschreibung, Guid? SpezialrolleId, string? Kuerzel, string? Farbe, double? Breite, double? Laenge, bool Aktiv);

/// <summary>Vorlage anlegen oder ändern; Standort beide Werte oder keiner.</summary>
/// <param name="Name">Name, höchstens 80 Zeichen.</param>
/// <param name="Beschreibung">Beschreibung, höchstens 500 Zeichen.</param>
/// <param name="SpezialrolleId">Spezialrolle oder leer.</param>
/// <param name="Kuerzel">Kürzel, höchstens 4 Zeichen.</param>
/// <param name="Farbe">Farbe als #rrggbb oder leer.</param>
/// <param name="Breite">Breitengrad oder leer.</param>
/// <param name="Laenge">Längengrad oder leer.</param>
/// <param name="Aktiv">Aktiv.</param>
public sealed record VorlageExterneSpeichernAnfrage(string Name, string? Beschreibung, Guid? SpezialrolleId, string? Kuerzel, string? Farbe, double? Breite, double? Laenge, bool Aktiv);

/// <summary>Einstellungen für alle Einsätze der Organisation.</summary>
/// <param name="StandardTon">Ton kritischer Alarme ohne eigenen Ton des Typs.</param>
/// <param name="NachrichtenOhneRolle">Personen ohne Spezialrolle dürfen Nachrichten senden.</param>
/// <param name="AlleNachrichtenLesen">Alle angemeldeten Personen dürfen Nachrichten laufender Einsätze lesen.</param>
public sealed record EinsatzeinstellungenDto(string StandardTon, bool NachrichtenOhneRolle, bool AlleNachrichtenLesen);

/// <summary>Ton für kritische Alarme.</summary>
/// <param name="Schluessel">Schlüssel, z. B. «horn2».</param>
/// <param name="Gruppe">Gruppe: «horn», «siren», «tone».</param>
public sealed record TonDto(string Schluessel, string Gruppe);

/// <summary>Alles für die Verwaltung der Einsatzkonfiguration auf einmal.</summary>
/// <param name="Einsatztypen">Einsatztypen ohne gelöschte, nach Reihenfolge.</param>
/// <param name="Einrueckoptionen">Einrückoptionen.</param>
/// <param name="Spezialrollen">Spezialrollen.</param>
/// <param name="Einstellungen">Einstellungen.</param>
/// <param name="Funktionen">Schlüssel aller Funktionen.</param>
/// <param name="Toene">Töne.</param>
/// <param name="Benutzerrollen">Benutzerrollen für die Auswahl der Startrollen (ohne Systemadministrator, er darf immer).</param>
public sealed record EinsatzkonfigurationDto(
    IReadOnlyList<EinsatztypDto> Einsatztypen,
    IReadOnlyList<EinrueckoptionDto> Einrueckoptionen,
    IReadOnlyList<SpezialrolleDto> Spezialrollen,
    EinsatzeinstellungenDto Einstellungen,
    IReadOnlyList<string> Funktionen,
    IReadOnlyList<TonDto> Toene,
    IReadOnlyList<BenutzerrolleKurzDto> Benutzerrollen);

/// <summary>Benutzerrolle für Auswahllisten.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
public sealed record BenutzerrolleKurzDto(Guid Id, string Name);

/// <summary>Einsatztyp für die Einsatz-App: was die Person damit tun darf und welche Funktionen an sind (FU-02).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Farbe">Farbe.</param>
/// <param name="Kategorie">Kategorie.</param>
/// <param name="DarfStarten">Die Person darf ihn starten.</param>
/// <param name="Funktionen">Eingeschaltete Funktionen.</param>
/// <param name="Aufzeichnung">Vorauswahl «Aufzeichnen» beim Start (AR-01).</param>
public sealed record EinsatztypKurzDto(Guid Id, string Name, string Farbe, string Kategorie, bool DarfStarten, IReadOnlyList<string> Funktionen, bool Aufzeichnung);

namespace Swiftwater.Dokumente.Contracts;

/// <summary>Wer liest, redigiert oder vorschlägt (DO-03).</summary>
/// <param name="Alle">Alle angemeldeten Mitglieder.</param>
/// <param name="Gruppen">Einsatzgruppen.</param>
/// <param name="Rollen">Benutzerrollen.</param>
public sealed record ZugriffDto(bool Alle, IReadOnlyList<Guid> Gruppen, IReadOnlyList<Guid> Rollen);

/// <summary>Lesebestätigung eines Eintrags (DO-06).</summary>
/// <param name="Pflicht">keine, alle oder zielgruppe.</param>
/// <param name="Zielgruppe">Einsatzgruppen bzw. Benutzerrollen bei «zielgruppe».</param>
/// <param name="FristTage">Frist in Tagen oder leer.</param>
/// <param name="NurWesentlich">Neue Bestätigung nur bei wesentlichen Änderungen.</param>
public sealed record BestaetigungDto(string Pflicht, ZugriffDto Zielgruppe, int? FristTage, bool NurWesentlich);

/// <summary>Ein Ordner der Ablage.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="ElternId">Übergeordneter Ordner oder leer.</param>
/// <param name="Name">Name.</param>
/// <param name="Reihenfolge">Position unter den Geschwistern.</param>
/// <param name="Lesen">Wer liest.</param>
/// <param name="Redaktion">Wer pflegt.</param>
/// <param name="Vorschlagen">Wer vorschlägt.</param>
/// <param name="Teilbar">Mit Externen teilbar.</param>
/// <param name="Eingeschraenkt">Nicht für alle lesbar (Kennzeichen im Baum).</param>
/// <param name="Redigieren">Die Person pflegt die Einträge.</param>
/// <param name="DarfVorschlagen">Die Person macht Vorschläge.</param>
/// <param name="Eintraege">Anzahl sichtbarer Einträge direkt im Ordner.</param>
/// <param name="Personen">Anzahl Mitglieder, die den Ordner sehen (nur Verwaltung).</param>
public sealed record OrdnerDto(
    Guid Id,
    Guid? ElternId,
    string Name,
    int Reihenfolge,
    ZugriffDto Lesen,
    ZugriffDto Redaktion,
    ZugriffDto Vorschlagen,
    bool Teilbar,
    bool Eingeschraenkt,
    bool Redigieren,
    bool DarfVorschlagen,
    int Eintraege,
    int? Personen);

/// <summary>Ordner anlegen oder ändern.</summary>
/// <param name="ElternId">Übergeordneter Ordner (nur beim Anlegen).</param>
/// <param name="Name">Name, bis 80 Zeichen.</param>
/// <param name="Lesen">Wer liest.</param>
/// <param name="Redaktion">Wer pflegt.</param>
/// <param name="Vorschlagen">Wer vorschlägt.</param>
/// <param name="Teilbar">Mit Externen teilbar.</param>
public sealed record OrdnerAnfrage(Guid? ElternId, string? Name, ZugriffDto? Lesen, ZugriffDto? Redaktion, ZugriffDto? Vorschlagen, bool Teilbar);

/// <summary>Ordner oder Eintrag verschieben (DO-14).</summary>
/// <param name="Ziel">Neuer übergeordneter Ordner (bei Einträgen Pflicht).</param>
/// <param name="Reihenfolge">Position (nur Ordner).</param>
public sealed record VerschiebenAnfrage(Guid? Ziel, int Reihenfolge);

/// <summary>Ein Eintrag aus Sicht der Person.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="OrdnerId">Ordner.</param>
/// <param name="Art">datei, seite oder link.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Schlagwoerter">Schlagwörter.</param>
/// <param name="UeberpruefenBis">Überprüfen bis.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Einsatztypen">Einsatztypen («Für diesen Einsatz»).</param>
/// <param name="Standorte">Feste Standorte.</param>
/// <param name="Url">Adresse eines Links.</param>
/// <param name="Offline">Von der Redaktion offline bestimmt.</param>
/// <param name="Version">Laufende Version.</param>
/// <param name="Dateiname">Dateiname der laufenden Version.</param>
/// <param name="Inhaltstyp">Inhaltstyp der laufenden Version.</param>
/// <param name="Groesse">Grösse der laufenden Version in Bytes.</param>
/// <param name="Anzeigen">Die App zeigt die Datei an (PDF, Bild), sonst herunterladen.</param>
/// <param name="Bestaetigung">Einstellung der Lesebestätigung.</param>
/// <param name="Geaendert">Letzte Änderung.</param>
/// <param name="Favorit">Favorit der Person.</param>
/// <param name="Pflichtig">Die Person muss bestätigen.</param>
/// <param name="Bestaetigt">Die Person hat die geltende Version bestätigt.</param>
/// <param name="Frist">Frist der Bestätigung.</param>
/// <param name="Redigieren">Die Person pflegt den Eintrag.</param>
public sealed record EintragDto(
    Guid Id,
    Guid OrdnerId,
    string Art,
    string Titel,
    string Beschreibung,
    IReadOnlyList<string> Schlagwoerter,
    DateOnly? UeberpruefenBis,
    bool Aktiv,
    IReadOnlyList<Guid> Einsatztypen,
    IReadOnlyList<Guid> Standorte,
    string? Url,
    bool Offline,
    int Version,
    string? Dateiname,
    string? Inhaltstyp,
    long? Groesse,
    bool Anzeigen,
    BestaetigungDto Bestaetigung,
    DateTimeOffset Geaendert,
    bool Favorit,
    bool Pflichtig,
    bool Bestaetigt,
    DateTimeOffset? Frist,
    bool Redigieren);

/// <summary>Version einer Datei.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Nummer">Nummer.</param>
/// <param name="Dateiname">Dateiname.</param>
/// <param name="Groesse">Grösse in Bytes.</param>
/// <param name="Wesentlich">Wesentliche Änderung.</param>
/// <param name="Erstellt">Hochgeladen.</param>
/// <param name="Von">Name der Person.</param>
public sealed record VersionDto(Guid Id, int Nummer, string Dateiname, long Groesse, bool Wesentlich, DateTimeOffset Erstellt, string? Von);

/// <summary>Eintrag mit Text der Seite, Versionen und Ordnerpfad.</summary>
/// <param name="Eintrag">Eintrag.</param>
/// <param name="Inhalt">Text einer Seite (Markdown).</param>
/// <param name="Versionen">Versionen einer Datei, neueste zuerst.</param>
/// <param name="Pfad">Namen der Ordner von der Wurzel.</param>
/// <param name="DarfVorschlagen">Die Person macht Vorschläge zu diesem Eintrag.</param>
public sealed record EintragDetailDto(EintragDto Eintrag, string? Inhalt, IReadOnlyList<VersionDto> Versionen, IReadOnlyList<string> Pfad, bool DarfVorschlagen);

/// <summary>Eintrag anlegen (Seite, Link) oder ändern.</summary>
/// <param name="OrdnerId">Ordner (nur beim Anlegen).</param>
/// <param name="Art">seite oder link (nur beim Anlegen; Dateien entstehen beim Hochladen).</param>
/// <param name="Titel">Titel.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Schlagwoerter">Schlagwörter.</param>
/// <param name="UeberpruefenBis">Überprüfen bis.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Einsatztypen">Einsatztypen.</param>
/// <param name="Standorte">Feste Standorte.</param>
/// <param name="Inhalt">Text einer Seite.</param>
/// <param name="Url">Adresse eines Links.</param>
/// <param name="Offline">Offline für alle.</param>
/// <param name="Bestaetigung">Lesebestätigung.</param>
/// <param name="Wesentlich">Geänderter Text einer Seite ist wesentlich.</param>
public sealed record EintragAnfrage(
    Guid? OrdnerId,
    string? Art,
    string? Titel,
    string? Beschreibung,
    IReadOnlyList<string>? Schlagwoerter,
    DateOnly? UeberpruefenBis,
    bool Aktiv,
    IReadOnlyList<Guid>? Einsatztypen,
    IReadOnlyList<Guid>? Standorte,
    string? Inhalt,
    string? Url,
    bool Offline,
    BestaetigungDto? Bestaetigung,
    bool Wesentlich);

/// <summary>Die Ablage aus Sicht der Person: sichtbare Ordner und Einträge (DO-01, DO-09).</summary>
/// <param name="Ordner">Sichtbare Ordner.</param>
/// <param name="Eintraege">Sichtbare Einträge (deaktivierte nur für die Redaktion).</param>
/// <param name="Zuletzt">Zuletzt geöffnete Einträge, neueste zuerst.</param>
/// <param name="Abschnitte">Abschnitte des Fensters «Dokumente».</param>
/// <param name="PersonenOrdnen">Personen ordnen die Abschnitte für sich.</param>
/// <param name="OfflineMb">Höchstgrösse des Offline-Stands je Gerät.</param>
/// <param name="Verwalten">Recht «Dokumentenablage verwalten».</param>
/// <param name="OffeneVorschlaege">Offene Vorschläge der Person.</param>
public sealed record AblageDto(
    IReadOnlyList<OrdnerDto> Ordner,
    IReadOnlyList<EintragDto> Eintraege,
    IReadOnlyList<Guid> Zuletzt,
    IReadOnlyList<string> Abschnitte,
    bool PersonenOrdnen,
    int OfflineMb,
    bool Verwalten,
    int OffeneVorschlaege);

/// <summary>Fundstelle der Suche (DO-05).</summary>
/// <param name="EintragId">Eintrag.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Feld">titel, beschreibung, schlagwort, text oder datei.</param>
/// <param name="Ausschnitt">Text um die Fundstelle.</param>
/// <param name="Seite">Seite im PDF.</param>
public sealed record SuchtrefferDto(Guid EintragId, string Titel, string Feld, string? Ausschnitt, int? Seite);

/// <summary>Stand der Lesebestätigung einer Person (DO-06).</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Name">Name.</param>
/// <param name="Pflichtig">Muss bestätigen.</param>
/// <param name="Version">Bestätigte Version.</param>
/// <param name="Zeit">Zeit der Bestätigung.</param>
/// <param name="Aktuell">Die geltende Version ist bestätigt.</param>
/// <param name="Erinnert">Letzte Erinnerung.</param>
public sealed record BestaetigungsstandDto(Guid KontoId, string Name, bool Pflichtig, int? Version, DateTimeOffset? Zeit, bool Aktuell, DateTimeOffset? Erinnert);

/// <summary>Übersicht der Lesebestätigungen eines Eintrags.</summary>
/// <param name="Version">Geltende Version.</param>
/// <param name="Frist">Frist.</param>
/// <param name="Personen">Personen, die den Eintrag lesen dürfen.</param>
public sealed record BestaetigungenDto(int Version, DateTimeOffset? Frist, IReadOnlyList<BestaetigungsstandDto> Personen);

/// <summary>Ein Vorschlag an die Redaktion (DO-07).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="OrdnerId">Ordner.</param>
/// <param name="EintragId">Eintrag bei neuer Version oder Hinweis.</param>
/// <param name="EintragTitel">Titel des Eintrags.</param>
/// <param name="Art">neu, version oder hinweis.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Text">Text.</param>
/// <param name="Dateiname">Angehängte Datei.</param>
/// <param name="Groesse">Grösse der Datei.</param>
/// <param name="Stand">offen, uebernommen, abgelehnt oder erledigt.</param>
/// <param name="Antwort">Antwort der Redaktion.</param>
/// <param name="Erstellt">Erstellt.</param>
/// <param name="Person">Name der vorschlagenden Person.</param>
/// <param name="Eigener">Vorschlag der Person selbst.</param>
public sealed record VorschlagDto(
    Guid Id,
    Guid OrdnerId,
    Guid? EintragId,
    string? EintragTitel,
    string Art,
    string Titel,
    string Text,
    string? Dateiname,
    long? Groesse,
    string Stand,
    string? Antwort,
    DateTimeOffset Erstellt,
    string Person,
    bool Eigener);

/// <summary>Vorschlag machen.</summary>
/// <param name="OrdnerId">Ordner (bei Einträgen dessen Ordner).</param>
/// <param name="EintragId">Eintrag bei neuer Version oder Hinweis.</param>
/// <param name="Art">neu, version oder hinweis.</param>
/// <param name="Titel">Titel.</param>
/// <param name="Text">Text.</param>
public sealed record VorschlagAnfrage(Guid? OrdnerId, Guid? EintragId, string? Art, string? Titel, string? Text);

/// <summary>Vorschlag bearbeiten.</summary>
/// <param name="Stand">uebernommen, abgelehnt oder erledigt.</param>
/// <param name="Antwort">Begründung (bei Ablehnung Pflicht).</param>
public sealed record VorschlagBearbeitenAnfrage(string? Stand, string? Antwort);

/// <summary>Ein Dateityp aus dem Katalog.</summary>
/// <param name="Code">Kennung.</param>
/// <param name="Endungen">Endungen.</param>
/// <param name="Anzeigen">Wird in der App angezeigt.</param>
public sealed record DateitypDto(string Code, IReadOnlyList<string> Endungen, bool Anzeigen);

/// <summary>Einstellungen der Ablage (DO-08 bis DO-11).</summary>
/// <param name="Dateitypen">Eingeschaltete Dateitypen.</param>
/// <param name="Endungen">Freie Endungen.</param>
/// <param name="DateiMb">Höchstgrösse je Datei.</param>
/// <param name="SpeicherMb">Speicher insgesamt.</param>
/// <param name="Versionen">Aufbewahrte Versionen.</param>
/// <param name="OfflineMb">Offline-Stand je Gerät.</param>
/// <param name="NurTeilbare">An Externe nur aus teilbaren Ordnern.</param>
/// <param name="ExternHerunterladen">Vorgabe Herunterladen für Externe.</param>
/// <param name="ExternProStunde">Vorgabe Abrufe je Stunde.</param>
/// <param name="Abschnitte">Abschnitte des Fensters «Dokumente».</param>
/// <param name="PersonenOrdnen">Personen ordnen die Abschnitte für sich.</param>
public sealed record AblageeinstellungenDto(
    IReadOnlyList<string> Dateitypen,
    IReadOnlyList<string> Endungen,
    int DateiMb,
    int SpeicherMb,
    int Versionen,
    int OfflineMb,
    bool NurTeilbare,
    bool ExternHerunterladen,
    int ExternProStunde,
    IReadOnlyList<string> Abschnitte,
    bool PersonenOrdnen);

/// <summary>Verwaltung der Ablage: Einstellungen, Katalog, belegter Speicher.</summary>
/// <param name="Einstellungen">Einstellungen.</param>
/// <param name="Katalog">Dateitypen.</param>
/// <param name="AlleAbschnitte">Mögliche Abschnitte.</param>
/// <param name="BelegtBytes">Belegter Speicher.</param>
/// <param name="OffeneVorschlaege">Offene Vorschläge im Eingang.</param>
public sealed record AblageVerwaltungDto(AblageeinstellungenDto Einstellungen, IReadOnlyList<DateitypDto> Katalog, IReadOnlyList<string> AlleAbschnitte, long BelegtBytes, int OffeneVorschlaege);

/// <summary>Eintrag an Externe freigeben (DO-11).</summary>
/// <param name="EintragId">Eintrag.</param>
/// <param name="Herunterladen">Herunterladen erlaubt; leer = Vorgabe.</param>
/// <param name="ProStunde">Abrufe je Stunde; leer = Vorgabe.</param>
public sealed record ExternAnfrage(Guid EintragId, bool? Herunterladen, int? ProStunde);

/// <summary>Freigabe an Externe.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="EintragId">Eintrag.</param>
/// <param name="Titel">Titel des Eintrags.</param>
/// <param name="Herunterladen">Herunterladen erlaubt.</param>
/// <param name="ProStunde">Abrufe je Stunde.</param>
/// <param name="Abrufe">Bisherige Abrufe.</param>
/// <param name="Erstellt">Erstellt.</param>
/// <param name="Gueltig">Nicht zurückgenommen.</param>
public sealed record ExternDto(Guid Id, Guid EintragId, string Titel, bool Herunterladen, int ProStunde, int Abrufe, DateTimeOffset Erstellt, bool Gueltig);

/// <summary>Neue Freigabe mit dem Token (nur einmal sichtbar).</summary>
/// <param name="Freigabe">Freigabe.</param>
/// <param name="Token">Token für die Gastseite.</param>
public sealed record ExternNeuDto(ExternDto Freigabe, string Token);

/// <summary>Ein Eintrag auf der Gastseite für Externe.</summary>
/// <param name="Titel">Titel.</param>
/// <param name="Beschreibung">Beschreibung.</param>
/// <param name="Art">datei, seite oder link.</param>
/// <param name="Inhalt">Text einer Seite.</param>
/// <param name="Url">Adresse eines Links.</param>
/// <param name="Dateiname">Dateiname.</param>
/// <param name="Inhaltstyp">Inhaltstyp.</param>
/// <param name="Anzeigen">Wird angezeigt.</param>
/// <param name="Herunterladen">Herunterladen erlaubt.</param>
public sealed record GastDokumentDto(string Titel, string Beschreibung, string Art, string? Inhalt, string? Url, string? Dateiname, string? Inhaltstyp, bool Anzeigen, bool Herunterladen);

/// <summary>Foto im Einsatz (FO-01, FO-04).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KontoId">Aufnehmende Person.</param>
/// <param name="Person">Name.</param>
/// <param name="Aufnahme">Zeitpunkt der Aufnahme.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Genauigkeit">Genauigkeit in Metern.</param>
/// <param name="Richtung">Blickrichtung in Grad.</param>
/// <param name="Bemerkung">Bemerkung.</param>
/// <param name="Aendern">Die Person darf Bemerkung ändern und löschen.</param>
public sealed record FotoDto(
    Guid Id,
    Guid KontoId,
    string Person,
    DateTimeOffset Aufnahme,
    double? Breite,
    double? Laenge,
    double? Genauigkeit,
    double? Richtung,
    string? Bemerkung,
    bool Aendern);

/// <summary>Foto senden (FO-01 bis FO-03); Bilder als Base64 (JPEG).</summary>
/// <param name="Bild">Bild (JPEG, vom Gerät verkleinert).</param>
/// <param name="Vorschau">Vorschaubild (JPEG, 320 Pixel); leer = das Bild selbst.</param>
/// <param name="Aufnahme">Zeitpunkt der Aufnahme (höchstens 24 Stunden zurück).</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Genauigkeit">Genauigkeit in Metern.</param>
/// <param name="Richtung">Blickrichtung in Grad.</param>
/// <param name="Bemerkung">Bemerkung.</param>
public sealed record FotoAnfrage(string? Bild, string? Vorschau, DateTimeOffset? Aufnahme, double? Breite, double? Laenge, double? Genauigkeit, double? Richtung, string? Bemerkung);

/// <summary>Bemerkung eines Fotos ändern.</summary>
/// <param name="Bemerkung">Bemerkung.</param>
public sealed record FotoBemerkungAnfrage(string? Bemerkung);

/// <summary>Einstellungen der Fotos (FO-08).</summary>
/// <param name="SpeicherMb">Speicher je Einsatz.</param>
/// <param name="Kante">Längste Seite in Pixeln.</param>
/// <param name="Qualitaet">JPEG-Qualität in Prozent.</param>
public sealed record FotoeinstellungenDto(int SpeicherMb, int Kante, int Qualitaet);

/// <summary>Fotos eines Einsatzes.</summary>
/// <param name="Fotos">Fotos, neueste zuerst.</param>
/// <param name="Einstellungen">Einstellungen für das Gerät.</param>
/// <param name="BelegtBytes">Belegter Speicher des Einsatzes.</param>
public sealed record FotosDto(IReadOnlyList<FotoDto> Fotos, FotoeinstellungenDto Einstellungen, long BelegtBytes);

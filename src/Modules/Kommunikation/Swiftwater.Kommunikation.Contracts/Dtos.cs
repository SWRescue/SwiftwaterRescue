namespace Swiftwater.Kommunikation.Contracts;

/// <summary>Zielgruppe eines Kanals (FK-02).</summary>
/// <param name="Alle">Alle Teilnehmenden.</param>
/// <param name="Leitung">Einsatzleitung.</param>
/// <param name="Rollen">Spezialrollen.</param>
/// <param name="Optionen">Einrückoptionen.</param>
public sealed record ZielgruppeDto(bool Alle, bool Leitung, IReadOnlyList<Guid> Rollen, IReadOnlyList<Guid> Optionen);

/// <summary>Kanal in der Verwaltung.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Reihenfolge">Position.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Hoeren">Wer hört.</param>
/// <param name="Sprechen">Wer spricht.</param>
public sealed record KanalDto(Guid Id, string Name, int Reihenfolge, bool Aktiv, ZielgruppeDto Hoeren, ZielgruppeDto Sprechen);

/// <summary>Kanal anlegen oder ändern.</summary>
/// <param name="Name">Name, bis 40 Zeichen.</param>
/// <param name="Aktiv">Aktiv.</param>
/// <param name="Hoeren">Wer hört.</param>
/// <param name="Sprechen">Wer spricht.</param>
public sealed record KanalAnfrage(string? Name, bool Aktiv, ZielgruppeDto? Hoeren, ZielgruppeDto? Sprechen);

/// <summary>Funkeinstellungen der Organisation; Geheimnisse nur als «gesetzt» (FK-11).</summary>
/// <param name="DurchsagenAn">Durchsagen gesamt an (FK-17).</param>
/// <param name="MaxSekunden">Höchste Länge einer Durchsage.</param>
/// <param name="Mithoeren">Vorgabe «Mithören».</param>
/// <param name="SprechenOhneRolle">Personen ohne Spezialrolle dürfen sprechen.</param>
/// <param name="MedienUrl">LiveKit-Server.</param>
/// <param name="MedienSchluessel">API-Key.</param>
/// <param name="MedienGeheimnisGesetzt">API-Secret ist hinterlegt.</param>
/// <param name="TranskriptionUrl">Basisadresse des Transkriptionsdienstes (…/v1).</param>
/// <param name="TranskriptionModell">Modell.</param>
/// <param name="TranskriptionSchluesselGesetzt">Schlüssel ist hinterlegt.</param>
public sealed record FunkeinstellungenDto(
    bool DurchsagenAn,
    int MaxSekunden,
    bool Mithoeren,
    bool SprechenOhneRolle,
    string? MedienUrl,
    string? MedienSchluessel,
    bool MedienGeheimnisGesetzt,
    string? TranskriptionUrl,
    string? TranskriptionModell,
    bool TranskriptionSchluesselGesetzt);

/// <summary>Funkeinstellungen ändern; leere Geheimnisse behalten die bisherigen, «-» löscht den Schlüssel der Transkription.</summary>
/// <param name="DurchsagenAn">Durchsagen gesamt an.</param>
/// <param name="MaxSekunden">5 bis 300.</param>
/// <param name="Mithoeren">Vorgabe «Mithören».</param>
/// <param name="SprechenOhneRolle">Ohne Spezialrolle sprechen.</param>
/// <param name="MedienUrl">LiveKit-Server (wss:// oder https://), leer = keine Konferenz.</param>
/// <param name="MedienSchluessel">API-Key.</param>
/// <param name="MedienGeheimnis">Neues API-Secret oder leer.</param>
/// <param name="TranskriptionUrl">Basisadresse (…/v1), leer = keine Transkription.</param>
/// <param name="TranskriptionModell">Modell, Standard whisper-1.</param>
/// <param name="TranskriptionSchluessel">Neuer Schlüssel, leer = behalten, «-» = löschen.</param>
public sealed record FunkeinstellungenAnfrage(
    bool DurchsagenAn,
    int MaxSekunden,
    bool Mithoeren,
    bool SprechenOhneRolle,
    string? MedienUrl,
    string? MedienSchluessel,
    string? MedienGeheimnis,
    string? TranskriptionUrl,
    string? TranskriptionModell,
    string? TranskriptionSchluessel);

/// <summary>Funk je Einsatztyp (FK-11).</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Konferenz">Live-Konferenz.</param>
/// <param name="Durchsagen">Durchsagen.</param>
/// <param name="Transkription">Transkription.</param>
/// <param name="Externe">Links für Externe erlaubt.</param>
/// <param name="Kanaele">Kanäle des Einsatzes; leer = alle aktiven.</param>
/// <param name="Aufbewahrung">beides, transkript, aufnahme oder nichts.</param>
/// <param name="Stufe">Stufe der Meldung neuer Durchsagen; leer = wie Nachrichten.</param>
public sealed record FunkTypDto(Guid EinsatztypId, bool Konferenz, bool Durchsagen, bool Transkription, bool Externe, IReadOnlyList<Guid> Kanaele, string Aufbewahrung, string? Stufe);

/// <summary>Alles zur Verwaltung «Funk &amp; Konferenz».</summary>
/// <param name="Einstellungen">Einstellungen.</param>
/// <param name="Kanaele">Kanäle.</param>
/// <param name="Typen">Einstellungen je Einsatztyp (alle Typen).</param>
public sealed record FunkVerwaltungDto(FunkeinstellungenDto Einstellungen, IReadOnlyList<KanalDto> Kanaele, IReadOnlyList<FunkTypDto> Typen);

/// <summary>Ergebnis eines Verbindungstests.</summary>
/// <param name="Ok">Erfolgreich.</param>
/// <param name="Meldung">Code der Meldung (fehler.* bzw. Text des Dienstes).</param>
public sealed record VerbindungstestDto(bool Ok, string? Meldung);

/// <summary>Kanal im Einsatz aus Sicht der Person.</summary>
/// <param name="Id">Kennung.</param>
/// <param name="Name">Name.</param>
/// <param name="Hoeren">Darf hören.</param>
/// <param name="Sprechen">Darf sprechen.</param>
public sealed record FunkKanalDto(Guid Id, string Name, bool Hoeren, bool Sprechen);

/// <summary>Eine Durchsage (FK-07).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KanalId">Kanal.</param>
/// <param name="Kanal">Name des Kanals.</param>
/// <param name="KontoId">Sprechende Person oder leer bei Externen.</param>
/// <param name="Name">Name der sprechenden Person.</param>
/// <param name="Extern">Von einem Gastlink.</param>
/// <param name="Aufgenommen">Aufnahmezeitpunkt (FK-06).</param>
/// <param name="Gesendet">Sendezeitpunkt.</param>
/// <param name="DauerMs">Dauer.</param>
/// <param name="Aufnahme">Die Aufnahme besteht noch.</param>
/// <param name="Transkript">Transkript oder leer.</param>
/// <param name="TranskriptStand">offen, fertig, fehler oder aus.</param>
public sealed record DurchsageDto(
    Guid Id,
    Guid KanalId,
    string Kanal,
    Guid? KontoId,
    string Name,
    bool Extern,
    DateTimeOffset Aufgenommen,
    DateTimeOffset Gesendet,
    int DauerMs,
    bool Aufnahme,
    string? Transkript,
    string TranskriptStand);

/// <summary>Link für Externe (FK-10).</summary>
/// <param name="Id">Kennung.</param>
/// <param name="KanalId">Kanal.</param>
/// <param name="Name">Name der Organisation.</param>
/// <param name="Sprechen">Hören und sprechen.</param>
/// <param name="Erstellt">Erstellt.</param>
public sealed record GastlinkDto(Guid Id, Guid KanalId, string Name, bool Sprechen, DateTimeOffset Erstellt);

/// <summary>Neuer Gastlink mit dem Token (wird nur einmal angezeigt).</summary>
/// <param name="Link">Der Link.</param>
/// <param name="Token">Token für die Gastseite.</param>
public sealed record GastlinkNeuDto(GastlinkDto Link, string Token);

/// <summary>Gastlink anlegen.</summary>
/// <param name="KanalId">Kanal.</param>
/// <param name="Name">Name der Organisation.</param>
/// <param name="Sprechen">Hören und sprechen statt nur hören.</param>
public sealed record GastlinkAnfrage(Guid KanalId, string? Name, bool Sprechen);

/// <summary>Funk im Einsatz (FK-01 bis FK-18).</summary>
/// <param name="An">Funk ist beim Einsatztyp eingeschaltet.</param>
/// <param name="Durchsagen">Durchsagen möglich (FK-17).</param>
/// <param name="Konferenz">Live-Konferenz eingerichtet und eingeschaltet.</param>
/// <param name="Externe">Gastlinks erlaubt.</param>
/// <param name="Leitung">Die Person hat Rechte der Einsatzleitung.</param>
/// <param name="MaxSekunden">Höchste Länge einer Durchsage.</param>
/// <param name="Mithoeren">Vorgabe «Mithören».</param>
/// <param name="Kanaele">Kanäle des Einsatzes mit den Rechten der Person.</param>
/// <param name="AlleKanaele">Für die Leitung: alle aktiven Kanäle zur Auswahl.</param>
/// <param name="Stumm">Stummgeschaltete Identitäten je Kanal («kanal:identität»).</param>
/// <param name="Gaeste">Aktive Gastlinks (nur Leitung).</param>
public sealed record FunkDto(
    bool An,
    bool Durchsagen,
    bool Konferenz,
    bool Externe,
    bool Leitung,
    int MaxSekunden,
    bool Mithoeren,
    IReadOnlyList<FunkKanalDto> Kanaele,
    IReadOnlyList<FunkKanalDto> AlleKanaele,
    IReadOnlyList<string> Stumm,
    IReadOnlyList<GastlinkDto> Gaeste);

/// <summary>Kanäle des Einsatzes anpassen (FK-02).</summary>
/// <param name="Kanaele">Aktive Kanäle des Einsatzes.</param>
public sealed record EinsatzKanaeleAnfrage(IReadOnlyList<Guid> Kanaele);

/// <summary>Zugang zur Konferenz eines Kanals (FK-04).</summary>
/// <param name="Url">Adresse des Medienservers.</param>
/// <param name="Token">Zugangstoken (kurz gültig).</param>
/// <param name="Raum">Raum.</param>
/// <param name="Identitaet">Eigene Identität im Raum.</param>
/// <param name="Sprechen">Darf senden.</param>
public sealed record KonferenzDto(string Url, string Token, string Raum, string Identitaet, bool Sprechen);

/// <summary>Konferenz eines Kanals betreten bzw. verlassen.</summary>
/// <param name="KanalId">Kanal.</param>
/// <param name="Beigetreten">Beigetreten (sonst verlassen).</param>
public sealed record KonferenzBeitrittAnfrage(Guid KanalId, bool Beigetreten);

/// <summary>Stummschaltung in der Konferenz (FK-14).</summary>
/// <param name="KanalId">Kanal.</param>
/// <param name="Identitaet">Konto-Kennung oder «gast-…».</param>
/// <param name="Stumm">Stumm schalten oder aufheben.</param>
public sealed record StummAnfrage(Guid KanalId, string Identitaet, bool Stumm);

/// <summary>Gastseite (FK-10): kein Ort, keine Karte, keine Namen.</summary>
/// <param name="Typname">Einsatztyp.</param>
/// <param name="Kanal">Kanal.</param>
/// <param name="KanalId">Kanal.</param>
/// <param name="Name">Name der Externen.</param>
/// <param name="Sprechen">Darf sprechen.</param>
/// <param name="Laeuft">Einsatz läuft noch.</param>
/// <param name="Konferenz">Konferenz verfügbar.</param>
/// <param name="Durchsagen">Durchsagen verfügbar.</param>
/// <param name="MaxSekunden">Höchste Länge einer Durchsage.</param>
/// <param name="Einsatzkraefte">Einsatzkräfte nur als Spezialrolle bzw. Einrückoption.</param>
public sealed record GastFunkDto(string Typname, string Kanal, Guid KanalId, string Name, bool Sprechen, bool Laeuft, bool Konferenz, bool Durchsagen, int MaxSekunden, IReadOnlyList<string> Einsatzkraefte);

/// <summary>Postfach des E-Mail-Alarms; Passwort und Schlüssel nur als «gesetzt» (EM-08).</summary>
/// <param name="ImapAn">Abruf eingeschaltet.</param>
/// <param name="Host">Server.</param>
/// <param name="Port">Port.</param>
/// <param name="Sicherheit">ssl oder starttls.</param>
/// <param name="Benutzer">Benutzer.</param>
/// <param name="PasswortGesetzt">Passwort hinterlegt.</param>
/// <param name="Ordner">Ordner.</param>
/// <param name="IntervallS">Abstand des Abrufs.</param>
/// <param name="MaxAlterMin">Höchstalter einer E-Mail.</param>
/// <param name="SchluesselGesetzt">Schlüssel für Webhook und Cron-Job vorhanden.</param>
/// <param name="LetzterAbruf">Letzter Abruf.</param>
/// <param name="LetzterFehler">Code des letzten Fehlers.</param>
public sealed record MailpostfachDto(
    bool ImapAn,
    string? Host,
    int Port,
    string Sicherheit,
    string? Benutzer,
    bool PasswortGesetzt,
    string Ordner,
    int IntervallS,
    int MaxAlterMin,
    bool SchluesselGesetzt,
    DateTimeOffset? LetzterAbruf,
    string? LetzterFehler);

/// <summary>Postfach ändern; leeres Passwort behält das bisherige.</summary>
/// <param name="ImapAn">Abruf an.</param>
/// <param name="Host">Server.</param>
/// <param name="Port">Port.</param>
/// <param name="Sicherheit">ssl oder starttls.</param>
/// <param name="Benutzer">Benutzer.</param>
/// <param name="Passwort">Neues Passwort oder leer.</param>
/// <param name="Ordner">Ordner, Standard INBOX.</param>
/// <param name="IntervallS">30 bis 3600.</param>
/// <param name="MaxAlterMin">1 bis 1440.</param>
public sealed record MailpostfachAnfrage(bool ImapAn, string? Host, int Port, string? Sicherheit, string? Benutzer, string? Passwort, string? Ordner, int IntervallS, int MaxAlterMin);

/// <summary>Regel je Einsatztyp (EM-01 bis EM-05).</summary>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="An">Eingeschaltet.</param>
/// <param name="Schluesselwoerter">Schlüsselwörter; leer = jede E-Mail der erlaubten Absender.</param>
/// <param name="AuchImText">Auch im Text suchen.</param>
/// <param name="Absender">Erlaubte Adressen oder Domains.</param>
/// <param name="NurBestaetigt">Nur mit SPF, DKIM oder DMARC «pass».</param>
/// <param name="MitText">Meldung mit Text.</param>
/// <param name="Pls">Koordinaten werden zum PLS.</param>
/// <param name="Gruppen">Aufgebot; leer = alle aufbietbaren.</param>
public sealed record MailregelDto(Guid EinsatztypId, bool An, IReadOnlyList<string> Schluesselwoerter, bool AuchImText, IReadOnlyList<string> Absender, bool NurBestaetigt, bool MitText, bool Pls, IReadOnlyList<Guid> Gruppen);

/// <summary>Eine E-Mail im Verlauf.</summary>
/// <param name="Zeit">Verarbeitet.</param>
/// <param name="Datum">Datum der E-Mail.</param>
/// <param name="Absender">Absender.</param>
/// <param name="Betreff">Betreff.</param>
/// <param name="Weg">imap oder webhook.</param>
/// <param name="Ergebnis">Ergebnis-Code.</param>
/// <param name="EinsatztypId">Gewählter Einsatztyp.</param>
/// <param name="EinsatzId">Gestarteter bzw. vermerkter Einsatz.</param>
public sealed record MaileingangDto(DateTimeOffset Zeit, DateTimeOffset? Datum, string Absender, string Betreff, string Weg, string Ergebnis, Guid? EinsatztypId, Guid? EinsatzId);

/// <summary>Alles zur Verwaltung «E-Mail-Alarm».</summary>
/// <param name="Postfach">Postfach.</param>
/// <param name="Regeln">Regeln aller Einsatztypen.</param>
/// <param name="Verlauf">Die letzten 30 E-Mails.</param>
public sealed record MailalarmDto(MailpostfachDto Postfach, IReadOnlyList<MailregelDto> Regeln, IReadOnlyList<MaileingangDto> Verlauf);

/// <summary>Neuer Schlüssel für Webhook und Cron-Job (nur einmal angezeigt).</summary>
/// <param name="Schluessel">Schlüssel.</param>
public sealed record MailschluesselDto(string Schluessel);

/// <summary>Beispiel-E-Mail prüfen, ohne zu starten (EM-08).</summary>
/// <param name="Roh">Rohe E-Mail (Kopfzeilen und Text) oder leer.</param>
/// <param name="Absender">Absender, wenn keine rohe E-Mail.</param>
/// <param name="Betreff">Betreff.</param>
/// <param name="Text">Text.</param>
public sealed record MailpruefungAnfrage(string? Roh, string? Absender, string? Betreff, string? Text);

/// <summary>Ergebnis der Prüfung.</summary>
/// <param name="Ergebnis">Ergebnis-Code.</param>
/// <param name="EinsatztypId">Einsatztyp.</param>
/// <param name="Meldung">Meldung des Einsatzes.</param>
/// <param name="Breite">PLS aus Koordinaten.</param>
/// <param name="Laenge">PLS aus Koordinaten.</param>
/// <param name="Laeuft">Ein Einsatz dieses Typs läuft bereits (würde vermerkt).</param>
public sealed record MailpruefungDto(string Ergebnis, Guid? EinsatztypId, string? Meldung, double? Breite, double? Laenge, bool Laeuft);

/// <summary>Ergebnis eines Abrufs.</summary>
/// <param name="Anzahl">Verarbeitete E-Mails.</param>
/// <param name="Fehler">Code des Fehlers oder leer.</param>
public sealed record MailabrufDto(int Anzahl, string? Fehler);

/// <summary>Zustand einer nativen App (ER-01).</summary>
/// <param name="Geraet">Kennung der Installation.</param>
/// <param name="Plattform">Android oder Ios.</param>
/// <param name="Modell">Gerätemodell.</param>
/// <param name="Version">App-Version.</param>
/// <param name="Benachrichtigungen">Benachrichtigungen erlaubt.</param>
/// <param name="Push">Push eingerichtet.</param>
/// <param name="Standort">immer, app oder nie.</param>
/// <param name="Kritisch">Kritische Hinweise bzw. «Nicht stören» umgehen erlaubt.</param>
/// <param name="AkkuOptimiert">Android: Akku-Optimierung aktiv.</param>
/// <param name="Hintergrund">Abfrage im Hintergrund erlaubt.</param>
/// <param name="LetzterPush">Zuletzt empfangener Push.</param>
public sealed record GeraetezustandAnfrage(
    string Geraet,
    string Plattform,
    string? Modell,
    string? Version,
    bool Benachrichtigungen,
    bool Push,
    string Standort,
    bool Kritisch,
    bool? AkkuOptimiert,
    bool? Hintergrund,
    DateTimeOffset? LetzterPush);

/// <summary>Quittung eines stillen Tests (ER-03).</summary>
/// <param name="Geraet">Kennung der Installation.</param>
public sealed record QuittungAnfrage(string Geraet);

/// <summary>Bewertetes Gerät (ER-02).</summary>
/// <param name="Geraet">Kennung.</param>
/// <param name="Plattform">Android oder Ios.</param>
/// <param name="Modell">Modell.</param>
/// <param name="Version">App-Version.</param>
/// <param name="Stufe">gruen, gelb oder rot.</param>
/// <param name="Gruende">Codes der Gründe.</param>
/// <param name="Gemeldet">Letzte Meldung.</param>
/// <param name="TestQuittiert">Letzte Quittung.</param>
public sealed record GeraetDto(string Geraet, string Plattform, string? Modell, string Version, string Stufe, IReadOnlyList<string> Gruende, DateTimeOffset Gemeldet, DateTimeOffset? TestQuittiert);

/// <summary>Person mit ihren Geräten (ER-04).</summary>
/// <param name="KontoId">Person.</param>
/// <param name="Name">Name.</param>
/// <param name="Gruppen">Einsatzgruppen.</param>
/// <param name="Stufe">Nach dem besten Gerät; ohne App rot.</param>
/// <param name="Geraete">Geräte.</param>
public sealed record PersonErreichbarkeitDto(Guid KontoId, string Name, IReadOnlyList<Guid> Gruppen, string Stufe, IReadOnlyList<GeraetDto> Geraete);

/// <summary>Einstellungen der Erreichbarkeit und des Probealarms (ER-03, ER-05).</summary>
/// <param name="StillerTest">Stiller Test an.</param>
/// <param name="TestTage">Abstand in Tagen.</param>
/// <param name="Mindestversion">Mindestversion der App.</param>
/// <param name="Probealarm">Probealarm an.</param>
/// <param name="Wochentag">0 = Sonntag bis 6.</param>
/// <param name="Uhrzeit">Minuten nach Mitternacht (Ortszeit).</param>
/// <param name="Rhythmus">woche, zweiwochen, vierwochen oder monat.</param>
/// <param name="MonatsWoche">1 bis 4, 5 = letzter.</param>
/// <param name="Stufe">Stufe des Probealarms.</param>
/// <param name="Gruppen">Einsatzgruppen; leer = alle aktiven Personen.</param>
public sealed record ErreichbarkeitseinstellungenDto(bool StillerTest, int TestTage, string? Mindestversion, bool Probealarm, int Wochentag, int Uhrzeit, string Rhythmus, int MonatsWoche, string Stufe, IReadOnlyList<Guid> Gruppen);

/// <summary>Übersicht der Erreichbarkeit (ER-04).</summary>
/// <param name="Personen">Personen.</param>
/// <param name="Einstellungen">Einstellungen.</param>
/// <param name="LetzterTest">Letzter stiller Test.</param>
/// <param name="NaechsterProbealarm">Nächster Probealarm.</param>
public sealed record ErreichbarkeitDto(IReadOnlyList<PersonErreichbarkeitDto> Personen, ErreichbarkeitseinstellungenDto Einstellungen, DateTimeOffset? LetzterTest, DateTimeOffset? NaechsterProbealarm);

/// <summary>Eigene Erreichbarkeit für «Meine Einsätze» (ER-07).</summary>
/// <param name="Stufe">gruen, gelb, rot; «keine» ohne gemeldete App.</param>
/// <param name="Geraete">Eigene Geräte.</param>
/// <param name="NaechsterProbealarm">Nächster Probealarm.</param>
public sealed record MeineErreichbarkeitDto(string Stufe, IReadOnlyList<GeraetDto> Geraete, DateTimeOffset? NaechsterProbealarm);

/// <summary>Ergebnis eines Probealarms bzw. stillen Tests.</summary>
/// <param name="Empfaenger">Anzahl Personen bzw. Geräte.</param>
public sealed record VersandDto(int Empfaenger);

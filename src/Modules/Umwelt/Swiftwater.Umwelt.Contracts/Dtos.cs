namespace Swiftwater.Umwelt.Contracts;

/// <summary>Messstation mit aktuellen Werten (PA-01, PA-02).</summary>
/// <param name="Id">Stationsnummer des BAFU.</param>
/// <param name="Name">Ort der Station.</param>
/// <param name="Gewaesser">Gewässer, leer wenn unbekannt.</param>
/// <param name="See">Station an einem See.</param>
/// <param name="Breite">WGS84.</param>
/// <param name="Laenge">WGS84.</param>
/// <param name="Abfluss">m³/s.</param>
/// <param name="PegelMeereshoehe">Pegel in m ü. M.</param>
/// <param name="Pegel">Pegel in m über dem Nullpunkt.</param>
/// <param name="Temperatur">Wassertemperatur in °C.</param>
/// <param name="Gefahrenstufe">1 bis 5.</param>
/// <param name="Einordnung">Einordnung des BAFU (Deutsch).</param>
/// <param name="Messzeit">Jüngste Messung.</param>
/// <param name="DistanzM">Distanz zum nächsten Bezugspunkt in m, nur bei Stationen eines Einsatzes.</param>
public sealed record MessstationDto(
    string Id,
    string Name,
    string Gewaesser,
    bool See,
    double Breite,
    double Laenge,
    double? Abfluss,
    double? PegelMeereshoehe,
    double? Pegel,
    double? Temperatur,
    int? Gefahrenstufe,
    string? Einordnung,
    DateTimeOffset? Messzeit,
    double? DistanzM);

/// <summary>Alle Messstationen (Karte, Auswahl der persönlichen Stationen).</summary>
/// <param name="Stationen">Stationen mit ihren aktuellen Werten.</param>
/// <param name="Abgerufen">Letzter erfolgreicher Abruf.</param>
/// <param name="Erreichbar">Die Quellen haben zuletzt geantwortet.</param>
/// <param name="Meine">Persönliche Stationen der angemeldeten Person (PA-07).</param>
public sealed record MessstationenDto(IReadOnlyList<MessstationDto> Stationen, DateTimeOffset? Abgerufen, bool Erreichbar, IReadOnlyList<string> Meine);

/// <summary>Werte einer Station zu Beginn oder am Ende des Einsatzes (PA-06).</summary>
public sealed record EinsatzmessungDto(string Phase, DateTimeOffset Zeit, string StationId, string Name, double DistanzM,
    double? Abfluss, double? PegelMeereshoehe, double? Pegel, double? Temperatur, int? Gefahrenstufe, DateTimeOffset? Messzeit);

/// <summary>Messstationen eines Einsatzes: die nächsten zu den PLS, die festgehaltenen Werte und die Überwachung (PA-18).</summary>
public sealed record EinsatzMessstationenDto(
    IReadOnlyList<MessstationDto> Stationen,
    IReadOnlyList<EinsatzmessungDto> Protokoll,
    DateTimeOffset? Abgerufen,
    bool Erreichbar,
    PegelueberwachungDto? Ueberwachung);

/// <summary>Warnung bei steigendem Pegel oder Abfluss (PA-18).</summary>
/// <param name="StationId">Station.</param>
/// <param name="Name">Gewässer und Ort.</param>
/// <param name="Art"><c>abfluss</c> (m³/s), <c>pegel</c> (m) oder <c>gefahrenstufe</c>.</param>
/// <param name="Von">Vergleichswert.</param>
/// <param name="Bis">Aktueller Wert.</param>
/// <param name="Seit">Zeit des Vergleichswerts.</param>
/// <param name="Flussaufwaerts">Station flussaufwärts.</param>
/// <param name="Zeit">Messzeit.</param>
public sealed record PegelwarnungDto(string StationId, string Name, string Art, double Von, double Bis, DateTimeOffset Seit, bool Flussaufwaerts, DateTimeOffset Zeit);

/// <summary>Überwachte Station (PA-18).</summary>
public sealed record UeberwachteStationDto(string Id, string Name, bool Flussaufwaerts);

/// <summary>Schwallbetrieb im Umkreis eines PLS (PA-20).</summary>
public sealed record SchwallbetriebDto(Guid Id, string Name, double DistanzM, double Breite, double Laenge);

/// <summary>Überwachung von Pegel und Abfluss im Einsatz (PA-18, PA-20).</summary>
/// <param name="An">Warnung in der Verwaltung eingeschaltet.</param>
/// <param name="Warnungen">Warnungen der letzten 24 h, neueste zuerst.</param>
/// <param name="Stationen">Überwachte Stationen.</param>
/// <param name="Schwallbetriebe">Schwallbetriebe im Umkreis eines PLS.</param>
/// <param name="Geprueft">Letzte Prüfung.</param>
public sealed record PegelueberwachungDto(
    bool An,
    IReadOnlyList<PegelwarnungDto> Warnungen,
    IReadOnlyList<UeberwachteStationDto> Stationen,
    IReadOnlyList<SchwallbetriebDto> Schwallbetriebe,
    DateTimeOffset? Geprueft);

/// <summary>Einstellungen «Pegel und Abfluss» (PA-05).</summary>
/// <param name="UmkreisKm">Umkreis um jeden PLS (1 bis 100 km).</param>
/// <param name="Anzahl">Stationen je PLS (1 bis 10).</param>
/// <param name="Seen">Auch Stationen an Seen.</param>
/// <param name="WarnungAn">Warnung bei steigendem Pegel oder Abfluss (PA-18).</param>
/// <param name="AnstiegProzent">Anstieg des Abflusses in % (5 bis 200).</param>
/// <param name="AnstiegCm">Anstieg des Pegels in cm (2 bis 200).</param>
/// <param name="ZeitfensterMin">Zeitfenster in Minuten (10 bis 120).</param>
/// <param name="FlussaufwaertsKm">Umkreis für Stationen flussaufwärts in km (0 bis 100; 0 = keine).</param>
/// <param name="GefahrenstufeWarnen">Warnung bei höherer Gefahrenstufe.</param>
public sealed record UmwelteinstellungenDto(
    int UmkreisKm,
    int Anzahl,
    bool Seen,
    bool WarnungAn = true,
    int AnstiegProzent = 20,
    int AnstiegCm = 10,
    int ZeitfensterMin = 30,
    int FlussaufwaertsKm = 30,
    bool GefahrenstufeWarnen = true);

/// <summary>Stand einer Datenquelle (PA-08).</summary>
public sealed record QuellenstandDto(string Quelle, bool Eingeschaltet, bool Erreichbar, DateTimeOffset? Versucht, DateTimeOffset? Erfolgreich, int Stationen, int Werte, int Millisekunden, string? Fehler);

/// <summary>Persönliche Messstationen.</summary>
public sealed record MeineStationenAnfrage(IReadOnlyList<string> Stationen);

/// <summary>Texte einer Unwetterwarnung in einer Sprache, unverändert von MeteoSchweiz (UW-01).</summary>
public sealed record UnwettertextDto(string Sprache, string Ereignis, string Titel, string Beschreibung, string Anweisung);

/// <summary>Eine Unwetterwarnung (UW-01, UW-04).</summary>
/// <param name="Id">Kennung von MeteoAlarm.</param>
/// <param name="Typ">Gefahrentyp (Schlüssel, z. B. «gewitter»).</param>
/// <param name="Stufe">Gefahrenstufe 2 bis 5.</param>
/// <param name="Beginn">Gültig ab.</param>
/// <param name="Ende">Gültig bis.</param>
/// <param name="Gebiet">Bezeichnung der Warngebiete.</param>
/// <param name="Gebiete">Schlüssel der Warngebiete.</param>
/// <param name="Texte">Texte je Sprache.</param>
/// <param name="Pls">Im Einsatz: ein PLS liegt im Gebiet (mit Umkreis).</param>
/// <param name="Kraefte">Im Einsatz: Einsatzkräfte stehen im Gebiet.</param>
public sealed record UnwetterwarnungDto(
    string Id,
    string Typ,
    int Stufe,
    DateTimeOffset? Beginn,
    DateTimeOffset? Ende,
    string Gebiet,
    IReadOnlyList<string> Gebiete,
    IReadOnlyList<UnwettertextDto> Texte,
    bool Pls,
    bool Kraefte);

/// <summary>Warngebiet; Ringe als Listen von [Breite, Länge].</summary>
public sealed record WarngebietDto(string Schluessel, string Name, IReadOnlyList<IReadOnlyList<double[]>> Ringe);

/// <summary>Warnungen für die Karte (UW-01, UW-06, UW-09).</summary>
/// <param name="Warnungen">Aktuelle Warnungen der eingeschalteten Typen ab der Mindeststufe.</param>
/// <param name="Gebiete">Gebiete dieser Warnungen.</param>
/// <param name="Typen">In der Verwaltung eingeschaltete Gefahrentypen.</param>
/// <param name="Abgerufen">Letzter erfolgreicher Abruf.</param>
/// <param name="Erreichbar">Die Quelle hat zuletzt geantwortet.</param>
public sealed record UnwetterDto(IReadOnlyList<UnwetterwarnungDto> Warnungen, IReadOnlyList<WarngebietDto> Gebiete, IReadOnlyList<string> Typen, DateTimeOffset? Abgerufen, bool Erreichbar);

/// <summary>Warnungen, die einen Einsatz betreffen (UW-04).</summary>
public sealed record EinsatzUnwetterDto(IReadOnlyList<UnwetterwarnungDto> Betroffen, DateTimeOffset? Abgerufen, bool Erreichbar);

/// <summary>Einstellungen «Unwetterwarnungen» (UW-02, UW-05 bis UW-07).</summary>
/// <param name="Typen">Eingeschaltete Gefahrentypen.</param>
/// <param name="Mindeststufe">2 bis 5.</param>
/// <param name="OhneEinsatz">Warnungen auch ohne Einsatz auf der Karte.</param>
/// <param name="Melden">Neue oder höhere Warnungen den Teilnehmenden melden.</param>
/// <param name="UmkreisKm">Umkreis um PLS und Einsatzkräfte (0 bis 30 km).</param>
public sealed record UnwettereinstellungenDto(IReadOnlyList<string> Typen, int Mindeststufe, bool OhneEinsatz, bool Melden, int UmkreisKm);

/// <summary>Stand der Quelle der Unwetterwarnungen (UW-03, UW-07).</summary>
/// <param name="Alle">Warnungen im Feed (alle Typen und Stufen ab 2).</param>
/// <param name="Angezeigt">Davon nach den Einstellungen angezeigt.</param>
/// <param name="Abgerufen">Letzter erfolgreicher Abruf.</param>
/// <param name="Versucht">Letzter Versuch.</param>
/// <param name="Erreichbar">Der letzte Versuch hat geantwortet.</param>
/// <param name="Millisekunden">Dauer des letzten Versuchs.</param>
/// <param name="Fehler">Art des letzten Fehlers.</param>
/// <param name="Beispiel">Erste angezeigte Warnung als Text (Deutsch), nur nach «Jetzt abrufen».</param>
public sealed record UnwetterstandDto(int Alle, int Angezeigt, DateTimeOffset? Abgerufen, DateTimeOffset? Versucht, bool Erreichbar, int Millisekunden, string? Fehler, string? Beispiel);

// ---------- Kennlinie und Vorhersage der Fliessgeschwindigkeit (PA-09, PA-10, PA-12) ----------

/// <summary>Punkt der Kennlinie.</summary>
public sealed record KennpunktDto(double Abfluss, double? Pegel, double? Flaeche, double Geschwindigkeit);

/// <summary>Querprofil der Flussvermessung: [Distanz quer, Höhe m ü. M.].</summary>
public sealed record QuerprofilDto(int Gewiss, int Abstand, string Datum, string Abschnitt, IReadOnlyList<double[]> Punkte);

/// <summary>Kennlinie v = a·Q^m einer Station mit aktuellem Wert.</summary>
/// <param name="StationId">Station.</param>
/// <param name="Name">Ort der Station.</param>
/// <param name="Gewaesser">Gewässer.</param>
/// <param name="Quelle">profil, strickler, manuell oder keine.</param>
/// <param name="A">Faktor a.</param>
/// <param name="M">Exponent m.</param>
/// <param name="R2">Bestimmtheitsmass.</param>
/// <param name="Anzahl">Stundenwerte der Messreihe.</param>
/// <param name="AbflussTief">Kleinster Abfluss der Messreihe.</param>
/// <param name="AbflussHoch">Grösster Abfluss der Messreihe.</param>
/// <param name="Kennwerte">Kennwerte.</param>
/// <param name="Anpassung">[Q, v] der Messpunkte.</param>
/// <param name="Profile">Querprofile.</param>
/// <param name="Meldung">Code des Hinweises (station_fehlt, keine_vermessung, keine_stundenwerte, strickler, kein_profil, berechnung).</param>
/// <param name="Sohlenbreite">Bei «strickler»: m.</param>
/// <param name="Gefaelle">Bei «strickler»: m/m.</param>
/// <param name="Manuell">Von Hand übersteuert.</param>
/// <param name="Aktualisiert">Letzte Berechnung.</param>
/// <param name="Abfluss">Aktueller Abfluss.</param>
/// <param name="Geschwindigkeit">Mittlere Geschwindigkeit beim aktuellen Abfluss (m/s).</param>
/// <param name="Drift">Driftspanne beim aktuellen Abfluss.</param>
/// <param name="Schwellen">Abfluss der Gefahrenstufen 2 bis 5 des BAFU.</param>
public sealed record KennlinieDto(
    string StationId,
    string Name,
    string Gewaesser,
    string Quelle,
    double? A,
    double? M,
    double? R2,
    int? Anzahl,
    double? AbflussTief,
    double? AbflussHoch,
    IReadOnlyList<KennpunktDto> Kennwerte,
    IReadOnlyList<double[]> Anpassung,
    IReadOnlyList<QuerprofilDto> Profile,
    string? Meldung,
    double? Sohlenbreite,
    double? Gefaelle,
    bool Manuell,
    DateTimeOffset Aktualisiert,
    double? Abfluss,
    double? Geschwindigkeit,
    DriftspanneDto? Drift,
    IReadOnlyList<double> Schwellen);

/// <summary>Driftspanne in m/s: Unter-, Obergrenze (mit Marge) und Mitte.</summary>
public sealed record DriftspanneDto(double Tief, double Hoch, double Mitte);

/// <summary>Kurzangabe einer Kennlinie für die Liste der Verwaltung.</summary>
public sealed record KennlinieKurzDto(string StationId, string Name, string Gewaesser, string Quelle, double? A, double? M, bool Manuell, DateTimeOffset Aktualisiert, string? Meldung);

/// <summary>Aktuelle Fliessgeschwindigkeit einer Station mit Kennlinie (Popups, PA-12).</summary>
/// <param name="StationId">Station.</param>
/// <param name="Geschwindigkeit">Mittlere Geschwindigkeit (m/s).</param>
/// <param name="Drift">Driftspanne jetzt.</param>
/// <param name="In12h">Driftspanne in 12 h gemäss Vorhersage, leer = keine.</param>
/// <param name="Quelle">Quelle der Kennlinie.</param>
public sealed record StationsgeschwindigkeitDto(string StationId, double Geschwindigkeit, DriftspanneDto Drift, DriftspanneDto? In12h, string Quelle);

/// <summary>Kennlinie übersteuern; a und m leer = Übersteuerung aufheben und neu berechnen.</summary>
public sealed record KennlinieAnfrage(double? A, double? M);

/// <summary>Punkt der Vorhersage mit Driftspanne.</summary>
/// <param name="Zeit">Stunde.</param>
/// <param name="Abfluss">Abfluss (Median).</param>
/// <param name="Gemessen">Messwert statt Vorhersage.</param>
/// <param name="Drift">Driftspanne (mit der Spanne der Vorhersage).</param>
public sealed record VorhersagepunktDto(DateTimeOffset Zeit, double Abfluss, bool Gemessen, DriftspanneDto Drift);

/// <summary>Kennzahl nach einigen Stunden (0, 3, 12, 24, 48).</summary>
public sealed record KennzahlDto(int Stunden, double Abfluss, DriftspanneDto Drift);

/// <summary>Meldung zur Fliessgeschwindigkeit (PA-10).</summary>
public sealed record FliessmeldungDto(string Art, DateTimeOffset Zeit, string Titel, string Text);

/// <summary>Erwartete Abweichung vom eingestellten Wert im Horizont.</summary>
public sealed record FliessabweichungDto(int Stunden, double Abfluss, DriftspanneDto Drift);

/// <summary>
/// Vorhersage der Fliessgeschwindigkeit an der massgebenden Station des Einsatzes (PA-09).
/// </summary>
/// <param name="Zustand">bereit, berechnung (Kennlinie wird berechnet), keine_station, keine_kennlinie, keine_werte, kein_pls.</param>
/// <param name="StationId">Bezugsstation.</param>
/// <param name="Name">Ort der Station.</param>
/// <param name="Gewaesser">Gewässer.</param>
/// <param name="Breite">Lage der Station.</param>
/// <param name="Laenge">Lage der Station.</param>
/// <param name="DistanzM">Distanz zum PLS (entlang des Gewässers, sonst Luftlinie).</param>
/// <param name="Lage">unterhalb, oberhalb oder luft (Station relativ zum PLS).</param>
/// <param name="Quelle">Quelle der Kennlinie.</param>
/// <param name="Meldung">Hinweis der Kennlinie.</param>
/// <param name="Abfluss">Letzter Messwert.</param>
/// <param name="Messzeit">Zeit des Messwerts.</param>
/// <param name="VorhersageAusgabe">Ausgabe der BAFU-Vorhersage, leer = keine (der Abfluss bleibt).</param>
/// <param name="Reihe">Stündlich −12 h bis +96 h.</param>
/// <param name="Kennzahlen">Nach 0, 3, 12, 24 und 48 h.</param>
/// <param name="Eingestellt">Eingestellte Fliessgeschwindigkeit des Einsatzes (m/s).</param>
/// <param name="Vorschlag">Vorschlag jetzt (Mitte der Driftspanne), zum Übernehmen von Hand.</param>
/// <param name="Abweichung">Relevante Abweichung im Horizont.</param>
/// <param name="Letzte">Letzte Meldung.</param>
/// <param name="HorizontH">Horizont der Abweichung.</param>
public sealed record FliessvorhersageDto(
    string Zustand,
    string? StationId,
    string? Name,
    string? Gewaesser,
    double? Breite,
    double? Laenge,
    double? DistanzM,
    string? Lage,
    string? Quelle,
    string? Meldung,
    double? Abfluss,
    DateTimeOffset? Messzeit,
    DateTimeOffset? VorhersageAusgabe,
    IReadOnlyList<VorhersagepunktDto> Reihe,
    IReadOnlyList<KennzahlDto> Kennzahlen,
    double? Eingestellt,
    DriftspanneDto? Vorschlag,
    FliessabweichungDto? Abweichung,
    FliessmeldungDto? Letzte,
    int HorizontH);

/// <summary>Einstellungen der Fliessgeschwindigkeit: Faktoren der Drift und Schwellen der Meldungen (PA-09, PA-10).</summary>
/// <param name="DriftTief">Faktor der Untergrenze (0.5 bis 1.0).</param>
/// <param name="DriftHoch">Faktor der Obergrenze (0.6 bis 1.2).</param>
/// <param name="MargeProzent">Zusatzmarge der Obergrenze in % (0 bis 100).</param>
/// <param name="AbweichungProzent">Meldung ab Abweichung in % (5 bis 100).</param>
/// <param name="MindestKmh">Abweichung mindestens in km/h (0.2 bis 5).</param>
/// <param name="HorizontH">Horizont in Stunden (1 bis 48).</param>
/// <param name="AbflussProzent">Meldung ab Änderung des Abflusses in 3 h in % (5 bis 100).</param>
/// <param name="Gefahrenstufe">Höhere Gefahrenstufe melden.</param>
/// <param name="NeueVorhersage">Neue BAFU-Vorhersage mit deutlich höherem Abfluss melden.</param>
/// <param name="Alle">An alle Teilnehmenden statt nur an die Einsatzleitung.</param>
public sealed record FliesseinstellungenDto(
    double DriftTief,
    double DriftHoch,
    int MargeProzent,
    int AbweichungProzent,
    double MindestKmh,
    int HorizontH,
    int AbflussProzent,
    bool Gefahrenstufe,
    bool NeueVorhersage,
    bool Alle);

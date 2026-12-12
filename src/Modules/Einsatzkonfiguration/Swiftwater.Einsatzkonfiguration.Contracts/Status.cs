namespace Swiftwater.Einsatzkonfiguration.Contracts;

/// <summary>Ein Status der globalen Statusliste (ST-02).</summary>
/// <param name="Code">Stabiler Schlüssel: travel, base, site, task, water, pause, relieved, nopos, lost oder eigene «c_…»; neue leer.</param>
/// <param name="Name">Anzeigename, höchstens 40 Zeichen.</param>
/// <param name="Farbe">#rrggbb.</param>
/// <param name="Verfuegbar">Zählt als verfügbar.</param>
/// <param name="Aktiv">Aktiv (Systemstatus immer).</param>
/// <param name="System">Systemstatus: nicht löschbar, die Automatik arbeitet nur mit ihnen.</param>
public sealed record StatusartDto(string Code, string Name, string Farbe, bool Verfuegbar, bool Aktiv, bool System);

/// <summary>Status-Einstellungen eines Einsatztyps.</summary>
/// <param name="Aus">Ausgeblendete Status (die der Automatik bleiben).</param>
/// <param name="RadiusPls">Radius um den PLS in m (20 bis 5000).</param>
/// <param name="RadiusPosten">Radius um Posten in m.</param>
/// <param name="RadiusStandort">Radius um feste Standorte in m.</param>
/// <param name="RadiusMarkierung">Radius um Markierungen und Punkte in m.</param>
/// <param name="Warnung">Warnung «Unterwegs / Ziel unbekannt» (ST-09).</param>
public sealed record StatustypDto(IReadOnlyList<string> Aus, int RadiusPls, int RadiusPosten, int RadiusStandort, int RadiusMarkierung, bool Warnung);

/// <summary>Ziel einer Einrückoption (ST-03).</summary>
/// <param name="Zielart">keins, pls, posten oder standort.</param>
/// <param name="StandortId">Fester Standort; leer = der nächste.</param>
/// <param name="Folgezielart">keins, pls, posten oder standort.</param>
/// <param name="FolgeStandortId">Fester Standort des Folgeziels; leer = der nächste.</param>
/// <param name="Anfangsstatus">Status beim Einrücken; leer = abgeleitet.</param>
public sealed record StatuszielDto(string Zielart, Guid? StandortId, string Folgezielart, Guid? FolgeStandortId, string? Anfangsstatus);

/// <summary>Statusmeldungen und Eintreffzeit (ST-01 bis ST-09).</summary>
/// <param name="Liste">Statusliste in Reihenfolge.</param>
/// <param name="Umwegfaktor">Faktor auf die Luftlinie (1 bis 3, Vorgabe 1.4).</param>
/// <param name="RueckfallKmh">Geschwindigkeit, wenn die Person steht (5 bis 150, Vorgabe 50).</param>
/// <param name="RoutingArt">osrm, valhalla oder leer.</param>
/// <param name="RoutingUrl">Adresse des Routingdienstes.</param>
/// <param name="Typen">Einstellungen je Einsatztyp (ohne Eintrag gilt die Vorgabe).</param>
/// <param name="Ziele">Ziel je Einrückoption (Code; ohne Eintrag PLS bzw. keins).</param>
public sealed record StatusvorgabenDto(
    IReadOnlyList<StatusartDto> Liste,
    double Umwegfaktor,
    double RueckfallKmh,
    string? RoutingArt,
    string? RoutingUrl,
    IReadOnlyDictionary<Guid, StatustypDto> Typen,
    IReadOnlyDictionary<string, StatuszielDto> Ziele);

/// <summary>Verbindungstest des Routingdienstes mit noch ungespeicherten Angaben (ST-05).</summary>
/// <param name="Art">osrm oder valhalla.</param>
/// <param name="Url">Adresse.</param>
public sealed record RoutingTestAnfrage(string Art, string Url);

/// <summary>Ergebnis einer Fahrt beim Routingdienst.</summary>
/// <param name="Ok">Antwort mit Fahrzeit.</param>
/// <param name="Sekunden">Fahrzeit.</param>
/// <param name="Meter">Strecke.</param>
/// <param name="Millisekunden">Antwortzeit.</param>
/// <param name="Http">HTTP-Status oder leer.</param>
/// <param name="Fehler">Fehlertext oder leer.</param>
public sealed record RoutingErgebnisDto(bool Ok, double? Sekunden, double? Meter, long Millisekunden, int? Http, string? Fehler);

/// <summary>Fahrzeit über einen Routingdienst (OSRM oder Valhalla); Standorte kommen nie ins Log.</summary>
public interface IRoutingdienst
{
    Task<RoutingErgebnisDto> FahrtAsync(string art, string url, double vonBreite, double vonLaenge, double nachBreite, double nachLaenge, CancellationToken ct);
}

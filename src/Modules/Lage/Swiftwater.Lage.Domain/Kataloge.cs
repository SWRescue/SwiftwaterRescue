namespace Swiftwater.Lage.Domain;

/// <summary>Einsatzsymbol für Markierungen (MB-13): Datei <c>sym/&lt;Schlüssel&gt;.svg</c>, Satz = Teil vor dem Bindestrich.</summary>
/// <param name="Schluessel">z. B. «sw-ew».</param>
/// <param name="Kategorie">Gruppe in der Auswahl.</param>
/// <param name="Name">Bezeichnung, auch Standardname der Markierung.</param>
/// <param name="AnkerUnten">Das Symbol steht auf dem Punkt (sonst mittig).</param>
public sealed record Einsatzsymbol(string Schluessel, string Kategorie, string Name, bool AnkerUnten)
{
    public string Satz => Schluessel.Split('-')[0];
}

/// <summary>Kataloge der Lage: Einsatzsymbole, Kartenanbieter, Navigations-Apps, Koordinatensysteme.</summary>
public static class Kataloge
{
    // vor den Kartenanbietern, die es beim Initialisieren brauchen
    private static readonly double[] Schweiz = [45.8, 5.95, 47.82, 10.5];

    /// <summary>Symbolsätze: Schlüssel und Bezeichnung.</summary>
    public static readonly IReadOnlyList<(string Schluessel, string Name)> Symbolsaetze =
    [
        ("sz", "Taktische Symbole"),
        ("sw", "Swiftwater"),
    ];

    public static readonly IReadOnlyList<Einsatzsymbol> Symbole =
    [
        new("sz-el", "Führung", "Einsatzleitung (Ei Ltg)", true),
        new("sz-warterm", "Führung", "Warteraum Rettungsmittel (Warterm)", false),
        new("sz-helipl", "Führung", "Helikopterlandeplatz (Helipl)", false),
        new("sz-patsst", "Sanität", "Patientensammelstelle (Pat Sst)", false),
        new("sz-sanhist", "Sanität", "Sanitätshilfsstelle (San Hist)", false),
        new("sz-tsst", "Sanität", "Totensammelstelle (TSst)", false),
        new("sz-sstunv", "Betreuung", "Sammelstelle Unverletzte (Sst Unv)", false),
        new("sz-betreu", "Betreuung", "Betreuungsstelle (Betreu Stel)", false),
        new("sz-medien", "Betreuung", "Medientreffpunkt (Medien Tpt)", false),
        new("sz-streugut", "Betreuung", "Streugut-Sammelstelle (Streugut Sst)", false),
        new("sw-ew", "Wasserrettung", "Bootseinwasserung", false),
        new("sw-bo", "Wasserrettung", "Boot im Einsatz", false),
        new("sw-sp", "Wasserrettung", "Sicherungsposten", false),
        new("sw-bp", "Wasserrettung", "Beobachtungsposten", false),
        new("sw-tr", "Wasserrettung", "Seilsicherung / Traverse", false),
        new("sw-st", "Wasserrettung", "Rettungsstelle Ufer", false),
        new("sw-kp", "Führung", "Kommandoposten", false),
        new("sw-tp", "Führung", "Treffpunkt / Sammelplatz", false),
        new("sw-br", "Führung", "Bereitstellungsraum", false),
        new("sw-sh", "Sanität", "Sanitätshilfsstelle", false),
        new("sw-ps", "Sanität", "Patientensammelstelle", false),
        new("sw-hl", "Sanität", "Helikopter-Landeplatz", false),
        new("sw-am", "Sanität", "Ambulanz", false),
        new("sw-fw", "Partner", "Feuerwehr", false),
        new("sw-po", "Partner", "Polizei", false),
        new("sw-zs", "Partner", "Zivilschutz", false),
        new("sw-we", "Gefahren", "Gefahrenstelle (Wehr, Schwelle)", false),
        new("sw-wa", "Gefahren", "Walze / Rücklauf", false),
        new("sw-ab", "Allgemein", "Absperrung", false),
        new("sw-md", "Allgemein", "Materialdepot", false),
        new("sw-pk", "Allgemein", "Parkplatz Fahrzeuge", false),
        new("sw-fo", "Allgemein", "Fundort Gegenstand", false),
    ];

    /// <summary>Navigations-Apps (WZ-02).</summary>
    public static readonly IReadOnlyList<string> NavigationsApps = ["google", "apple", "waze", "geo"];

    /// <summary>Koordinatensysteme der Anzeige (WZ-03); die Umrechnung macht das Gerät.</summary>
    public static readonly IReadOnlyList<string> Koordinatensysteme = ["lv95", "lv03", "wgs84", "wgs84dms"];

    /// <summary>Freie Kartenanbieter ohne Schlüssel (KA-13); <c>own</c> = eigene Vektorkarte (KA-14).</summary>
    public static readonly IReadOnlyList<Kartenanbieter> Kartenanbieter =
    [
        new("swisstopo_sat", "Luftbild (swisstopo)", "sat", "https://wmts.geo.admin.ch/1.0.0/ch.swisstopo.swissimage/default/current/3857/{z}/{x}/{y}.jpeg", null, "© swisstopo", null, 19, 18, Schweiz, true,
            "https://www.swisstopo.admin.ch", "https://www.geo.admin.ch/de/nutzungsbedingungen", "OGD, frei nutzbar", "Schweiz und Liechtenstein",
            "SWISSIMAGE, Auflösung bis 10 cm. Quellenangabe «© swisstopo» Pflicht, Dienst nach «Fair Use» (keine Massendownloads). Ausserhalb der Schweiz und Liechtensteins leer."),
        new("eox_s2", "Luftbild weltweit (Sentinel-2)", "sat", "https://tiles.maps.eox.at/wmts/1.0.0/s2cloudless-2023_3857/default/g/{z}/{y}/{x}.jpg", null,
            "Sentinel-2 cloudless by EOX IT Services GmbH (Contains modified Copernicus Sentinel data 2023)", "https://s2maps.eu", 19, 15, null, true,
            "https://s2maps.eu", "https://s2maps.eu", "CC BY-NC-SA 4.0", "weltweit",
            "Satellitenbild ohne Wolken, Auflösung 10 m: Flussläufe, Seen und Wälder sind erkennbar, Häuser und Wege kaum. Nur für nicht-kommerzielle Nutzung, Quellenangabe Pflicht."),
        new("swisstopo", "Landeskarte (swisstopo)", "topo", "https://wmts.geo.admin.ch/1.0.0/ch.swisstopo.pixelkarte-farbe/default/current/3857/{z}/{x}/{y}.jpeg", null, "© swisstopo", null, 19, 18, Schweiz, true,
            "https://www.swisstopo.admin.ch", "https://www.geo.admin.ch/de/nutzungsbedingungen", "OGD, frei nutzbar", "Schweiz und Liechtenstein",
            "Landeskarten farbig. Quellenangabe «© swisstopo» Pflicht, «Fair Use»."),
        new("swisstopo_grey", "Landeskarte grau (swisstopo)", "topo", "https://wmts.geo.admin.ch/1.0.0/ch.swisstopo.pixelkarte-grau/default/current/3857/{z}/{x}/{y}.jpeg", null, "© swisstopo", null, 19, 18, Schweiz, false,
            "https://www.swisstopo.admin.ch", "https://www.geo.admin.ch/de/nutzungsbedingungen", "OGD, frei nutzbar", "Schweiz und Liechtenstein",
            "Landeskarten in Graustufen, farbige Marker sind darauf gut lesbar. Quellenangabe «© swisstopo» Pflicht, «Fair Use»."),
        new("osm", "OpenStreetMap", "street", "https://tile.openstreetmap.org/{z}/{x}/{y}.png", null, "© OpenStreetMap-Mitwirkende", "https://www.openstreetmap.org/copyright", 19, 19, null, true,
            "https://www.openstreetmap.org", "https://operations.osmfoundation.org/policies/tiles/", "ODbL, Tile Usage Policy", "weltweit",
            "Kachelserver der OSM Foundation, Gratisangebot ohne Zusicherung: kein starker Verkehr, kein Vorausladen ganzer Gebiete. Quellenangabe Pflicht."),
        new("osm_hot", "OSM Humanitarian", "street", "https://{s}.tile.openstreetmap.fr/hot/{z}/{x}/{y}.png", "abc",
            "© OpenStreetMap-Mitwirkende, Darstellung: Humanitarian OpenStreetMap Team, OSM France", "https://www.openstreetmap.org/copyright", 19, 19, null, false,
            "https://www.hotosm.org", "https://www.openstreetmap.fr/fonds-de-carte/", "CC0 (Darstellung), Daten ODbL", "weltweit",
            "Darstellung für humanitäre Einsätze, betrieben von OSM France. «Fair Use», ohne Zusicherung."),
        new(EigeneKarte, "OSM-Karte (eigener Server)", "vec", string.Empty, null, "© OpenStreetMap-Mitwirkende, Protomaps", "https://protomaps.com", 19, 15, null, true,
            "https://protomaps.com", "https://www.openstreetmap.org/copyright", "ODbL", "gemäss Datei",
            "Vektorkarte aus OpenStreetMap-Daten als PMTiles-Datei auf dem eigenen Server (Konfiguration «Lage:EigeneKarte»), Gewässer hervorgehoben. Es gehen keine Kartenausschnitte an Dritte. Wählbar, sobald die Datei eingerichtet ist."),
    ];

    public const string EigeneKarte = "own";

    public const string StandardKarte = "swisstopo_sat";

}

/// <summary>Kartenanbieter des Katalogs (KA-13).</summary>
/// <param name="Schluessel">Kennung.</param>
/// <param name="Name">Bezeichnung.</param>
/// <param name="Art">sat, topo, street oder vec.</param>
/// <param name="Url">Kachel-Adresse mit {z}, {x}, {y} (und {s}); bei der eigenen Karte aus der Konfiguration.</param>
/// <param name="Subdomains">Werte für {s}.</param>
/// <param name="Quellenangabe">Text der Quellenangabe.</param>
/// <param name="QuellenLink">Link der Quellenangabe.</param>
/// <param name="MaxZoom">Grösste Zoomstufe.</param>
/// <param name="NativZoom">Grösste Zoomstufe des Anbieters (darüber vergrössert).</param>
/// <param name="Abdeckung">[Süd, West, Nord, Ost] oder null = weltweit.</param>
/// <param name="Standard">Ohne Einstellung eingeschaltet.</param>
/// <param name="Website">Website des Anbieters.</param>
/// <param name="Bedingungen">Nutzungsbedingungen.</param>
/// <param name="Lizenz">Lizenz.</param>
/// <param name="Gebiet">Abdeckung in Worten.</param>
/// <param name="Hinweis">Hinweis für die Verwaltung.</param>
public sealed record Kartenanbieter(
    string Schluessel,
    string Name,
    string Art,
    string Url,
    string? Subdomains,
    string Quellenangabe,
    string? QuellenLink,
    int MaxZoom,
    int NativZoom,
    IReadOnlyList<double>? Abdeckung,
    bool Standard,
    string Website,
    string Bedingungen,
    string Lizenz,
    string Gebiet,
    string Hinweis);

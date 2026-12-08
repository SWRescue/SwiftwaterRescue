using System.Text.RegularExpressions;

namespace Swiftwater.Geodaten.Infrastructure.Quellen;

/// <summary>
/// Abschnitt «Geodaten» der Konfiguration. Verbindung zu PostGIS in <c>ConnectionStrings:PostGis</c>, Schlüssel der
/// PostGIS-API in <c>Geodaten:PostGisApi:Schluessel</c>: beides nur in der Konfiguration bzw. im Key Vault (ADR 0015).
/// </summary>
public sealed partial class GeodatenKonfiguration
{
    public const string Abschnitt = "Geodaten";
    public const string PostGisVerbindung = "PostGis";

    public PostGisKonfiguration PostGis { get; set; } = new();

    public PostGisApiKonfiguration PostGisApi { get; set; } = new();

    /// <summary>Overpass-Server im internen Netz erlauben (nur für Tests und eigene Server im lokalen Netz).</summary>
    public bool InterneAdressenErlaubt { get; set; }

    internal static bool TabelleGueltig(string name) => TabellenMuster().IsMatch(name);

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,62}(\\.[A-Za-z_][A-Za-z0-9_]{0,62})?$")]
    private static partial Regex TabellenMuster();
}

public sealed class PostGisKonfiguration
{
    /// <summary>Tabelle der Wasserläufe (id, waterway, name, geom LineString SRID 4326).</summary>
    public string Tabelle { get; set; } = "sw_waterways";

    /// <summary>Tabelle der Objekte am Gewässer (osm_type, osm_id, kind, name, water, tags, geom).</summary>
    public string ObjektTabelle { get; set; } = "sw_features";
}

public sealed class PostGisApiKonfiguration
{
    public string Adresse { get; set; } = "";

    public string Layer { get; set; } = "sw_waterways";

    public string ObjektLayer { get; set; } = "sw_features";

    /// <summary>API-Key (Header X-API-Key); geheim.</summary>
    public string Schluessel { get; set; } = "";
}

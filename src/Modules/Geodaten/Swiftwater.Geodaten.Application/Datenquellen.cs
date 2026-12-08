using Swiftwater.SharedKernel;

namespace Swiftwater.Geodaten.Application;

/// <summary>Gewässernetz und Objekte am Gewässer aus OpenStreetMap mit den eingeschalteten Servern (RC-03).</summary>
internal sealed class GeodatenDatenquellen(IGeodatenSpeicher speicher) : IDatenquellen
{
    private const string Osm = "© OpenStreetMap-Mitwirkende";
    private const string Odbl = "ODbL 1.0";
    private const string OsmLink = "https://www.openstreetmap.org/copyright";

    public async Task<IReadOnlyList<Datenquelle>> QuellenAsync(CancellationToken ct)
    {
        var e = await speicher.EinstellungenAsync(ct);
        var quellen = new List<Datenquelle> { new("geodaten", "OpenStreetMap", Osm, OsmLink, Odbl) };
        if (e.PostGisAn || e.PostGisApiAn)
        {
            quellen.Add(new("geodaten", "PostGIS", Osm, OsmLink, Odbl));
        }

        quellen.AddRange(e.OverpassAktiv.Select(s => new Datenquelle("geodaten", "Overpass API " + Host(s), Osm, s, Odbl)));
        return quellen;
    }

    private static string Host(string adresse) => Uri.TryCreate(adresse, UriKind.Absolute, out var u) ? u.Host : adresse;
}

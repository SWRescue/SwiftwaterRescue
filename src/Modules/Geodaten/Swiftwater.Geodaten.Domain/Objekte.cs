namespace Swiftwater.Geodaten.Domain;

/// <summary>Art eines Objekts am Gewässer (KA-16) mit Kürzel auf der Karte und Symbol in Listen.</summary>
public sealed record Objektart(string Schluessel, string Bezeichnung, string Kuerzel, string Symbol, bool AlsFlaeche);

/// <summary>Geometrie aus einer Quelle (GeoJSON-artig, Koordinaten als Punkte).</summary>
public sealed record Rohgeometrie(string Typ, IReadOnlyList<IReadOnlyList<Punkt>> Teile);

/// <summary>
/// Objekt am Gewässer: Referenz (N/W/R + OSM-ID), Art, Name, nächstes Gewässer, ausgewählte OSM-Merkmale, Lage (Punkt, Mitte der
/// Fläche bzw. halbe Länge der Linie) und Punkte (null bei einem Punkt).
/// </summary>
public sealed record ObjektAmGewaesser(
    string Ref,
    string Art,
    string Name,
    string? Gewaesser,
    IReadOnlyDictionary<string, string> Merkmale,
    double Breite,
    double Laenge,
    IReadOnlyList<Punkt>? Punkte,
    bool Linie);

/// <summary>Element einer Overpass-Antwort, schon gelesen.</summary>
public sealed record OsmElement(string Typ, long Id, IReadOnlyDictionary<string, string> Merkmale, Punkt? Lage, IReadOnlyList<Punkt> Geometrie);

public static class Objektarten
{
    public const int MaxJeKachel = 5_000;
    public const double Kachelgroesse = 0.1;

    public static readonly IReadOnlyList<Objektart> Alle =
    [
        new("dam", "Staumauer / Damm", "SM", "🧱", true),
        new("weir", "Wehr / Schwelle", "WE", "〰", false),
        new("plant", "Wasserkraftwerk", "KW", "⚡", true),
        new("lock", "Schleuse", "SL", "🚪", false),
        new("bridge", "Brücke über ein Gewässer", "BR", "🌉", false),
        new("slip", "Slipanlage / Einwasserung", "EW", "🛶", true),
        new("egress", "Ausstieg", "AS", "🪜", false),
        new("fall", "Wasserfall / Stromschnelle", "WF", "🌊", false),
        new("rack", "Rechen / Treibgutfang", "RE", "🧲", false),
        new("rescue", "Rettungspunkt", "RP", "🆘", false),
        new("ring", "Rettungsring", "RR", "🛟", false),
        new("pier", "Steg / Anlegestelle", "ST", "⚓", true),
    ];

    private static readonly IReadOnlyDictionary<string, Objektart> NachSchluessel = Alle.ToDictionary(a => a.Schluessel, StringComparer.Ordinal);

    /// <summary>Behaltene OSM-Merkmale.</summary>
    public static readonly IReadOnlyList<string> Merkmale =
    [
        "name", "bridge:name", "ref", "operator", "description", "note", "access", "website", "wikidata", "start_date", "waterway", "power", "plant:source",
        "generator:source", "plant:output:electricity", "generator:output:electricity", "leisure", "man_made", "emergency", "highway", "railway", "bridge",
        "bridge:structure", "layer", "canoe", "whitewater", "lock", "height", "width", "length", "material", "maxweight", "maxheight", "motorboat", "boat",
        "surface", "fee", "opening_hours", "phone",
    ];

    public static Objektart? Art(string schluessel) => NachSchluessel.GetValueOrDefault(schluessel);

    /// <summary>Objektart aus den OSM-Merkmalen, wie <c>classify</c> im Lua-Skript für PostGIS.</summary>
    public static string? Bestimmen(IReadOnlyDictionary<string, string> t, bool istWeg)
    {
        ArgumentNullException.ThrowIfNull(t);
        string? W(string k) => t.TryGetValue(k, out var v) ? v : null;
        static bool Hat(string? wert, string gesucht) => wert is not null && wert.Split(';').Any(p => p.Trim() == gesucht);
        var ww = W("waterway");
        return ww switch
        {
            "dam" => "dam",
            "weir" or "drop" => "weir",
            _ when ww == "lock_gate" || W("lock") == "yes" => "lock",
            _ when ww is "waterfall" or "rapids" || Hat(W("whitewater"), "rapid") => "fall",
            _ when ww == "debris_screen" || W("man_made") == "debris_screen" => "rack",
            _ when (W("power") == "plant" && W("plant:source") == "hydro") || (W("power") == "generator" && W("generator:source") == "hydro") => "plant",
            _ when W("leisure") == "slipway" || Hat(W("canoe"), "put_in") || Hat(W("whitewater"), "put_in") => "slip",
            _ when Hat(W("canoe"), "egress") || Hat(W("whitewater"), "egress") => "egress",
            _ when W("highway") == "emergency_access_point" || W("emergency") == "access_point" => "rescue",
            _ when W("emergency") == "life_ring" => "ring",
            _ when W("man_made") == "pier" || W("leisure") == "marina" => "pier",
            _ when istWeg && W("bridge") is { } b && b != "no" && (W("highway") is not null || W("railway") is not null) => "bridge",
            _ => null,
        };
    }

    /// <summary>Kachel eines Punkts.</summary>
    public static (int X, int Y) KachelVon(double breite, double laenge) =>
        ((int)Math.Floor(laenge / Kachelgroesse), (int)Math.Floor(breite / Kachelgroesse));

    /// <summary>Rechteck einer Kachel: Süd, West, Nord, Ost.</summary>
    public static (double Sued, double West, double Nord, double Ost) Kachel(int x, int y) =>
        (Math.Round(y * Kachelgroesse, 5), Math.Round(x * Kachelgroesse, 5), Math.Round((y + 1) * Kachelgroesse, 5), Math.Round((x + 1) * Kachelgroesse, 5));

    public static bool KachelGueltig(int x, int y) => x is >= -1800 and < 1800 && y is >= -900 and < 900;

    /// <summary>Einheitliches Objekt aus einer Quelle; null, wenn Art oder Geometrie nicht passen.</summary>
    public static ObjektAmGewaesser? Objekt(string referenz, string art, string? name, string? gewaesser, IReadOnlyDictionary<string, string>? merkmale, Rohgeometrie? g)
    {
        if (Art(art) is null || g is null)
        {
            return null;
        }

        IReadOnlyList<Punkt>? punkte = null;
        var linie = false;
        Punkt lage;
        switch (g.Typ)
        {
            case "Point" when g.Teile is [[var p, ..], ..] && p.Gueltig:
                lage = new Punkt(Geometrie.Runden(p.Breite), Geometrie.Runden(p.Laenge));
                break;
            case "LineString" or "MultiLineString" when g.Teile.Count > 0:
                var l = g.Teile[0].Where(x => x.Gueltig).Select(Gerundet).ToList();
                if (l.Count < 2)
                {
                    return null;
                }

                punkte = Geometrie.Ausduennen(l);
                linie = true;
                lage = Geometrie.Linienmitte(punkte);
                break;
            case "Polygon" or "MultiPolygon":
                var best = new List<Punkt>();
                foreach (var ring in g.Teile)
                {
                    var r = ring.Where(x => x.Gueltig).Select(Gerundet).ToList();
                    if (r.Count > 1 && r[0] == r[^1])
                    {
                        r.RemoveAt(r.Count - 1);
                    }

                    if (r.Count > best.Count)
                    {
                        best = r;
                    }
                }

                if (best.Count < 3)
                {
                    return null;
                }

                punkte = Geometrie.Ausduennen(best);
                lage = new Punkt(Geometrie.Runden(punkte.Average(x => x.Breite)), Geometrie.Runden(punkte.Average(x => x.Laenge)));
                break;
            default:
                return null;
        }

        var tags = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var k in Merkmale)
        {
            if (merkmale?.TryGetValue(k, out var v) == true && !string.IsNullOrEmpty(v))
            {
                tags[k] = Gewaessernetz.Kuerzen(v, 200);
            }
        }

        var nm = name?.Trim() is { Length: > 0 } n ? n : tags.GetValueOrDefault("name") ?? tags.GetValueOrDefault("bridge:name") ?? "";
        return new ObjektAmGewaesser(referenz, art, Gewaessernetz.Kuerzen(nm, 120), string.IsNullOrEmpty(gewaesser) ? null : Gewaessernetz.Kuerzen(gewaesser, 120),
            tags, lage.Breite, lage.Laenge, punkte, linie);
    }

    /// <summary>Overpass-Abfrage der Objekte einer Kachel, mit Wasserläufen für Brücken und Gewässernamen.</summary>
    public static string OverpassAbfrage((double Sued, double West, double Nord, double Ost) k)
    {
        var b = string.Join(',', new[] { k.Sued, k.West, k.Nord, k.Ost }.Select(x => x.ToString("F5", System.Globalization.CultureInfo.InvariantCulture)));
        string[] filter =
        [
            "[\"waterway\"~\"^(dam|weir|drop|lock_gate|waterfall|rapids|debris_screen)$\"]", "[\"lock\"=\"yes\"]", "[\"power\"=\"plant\"][\"plant:source\"=\"hydro\"]",
            "[\"power\"=\"generator\"][\"generator:source\"=\"hydro\"]", "[\"leisure\"~\"^(slipway|marina)$\"]", "[\"canoe\"]", "[\"whitewater\"]",
            "[\"man_made\"~\"^(pier|debris_screen)$\"]", "[\"highway\"=\"emergency_access_point\"]", "[\"emergency\"~\"^(access_point|life_ring)$\"]",
        ];
        var q = "[out:json][timeout:25];(" + string.Concat(filter.Select(f => $"node{f}({b});way{f}({b});"));
        q += $"way[\"bridge\"][\"bridge\"!=\"no\"][\"highway\"]({b});way[\"bridge\"][\"bridge\"!=\"no\"][\"railway\"]({b});";
        q += $"way[\"waterway\"~\"^(river|stream|canal)$\"]({b}););out geom;";
        q += $"(relation[\"type\"=\"multipolygon\"][\"power\"=\"plant\"][\"plant:source\"=\"hydro\"]({b});relation[\"type\"=\"multipolygon\"][\"leisure\"=\"marina\"]({b}););out center;";
        return q;
    }

    /// <summary>
    /// Overpass-Antwort aufbereiten wie das Skript für PostGIS: Brücken nur über Gewässer, Gewässer = nächster benannter
    /// Wasserlauf bis etwa 100 m, über ein Raster von Abschnitten.
    /// </summary>
    public static IReadOnlyList<ObjektAmGewaesser> AusOverpass(IReadOnlyList<OsmElement> elemente)
    {
        ArgumentNullException.ThrowIfNull(elemente);
        const double G = 0.002;
        var abschnitte = new List<(Punkt A, Punkt B, string? Name)>();
        var raster = new Dictionary<(long, long), List<int>>();
        static (long, long) Zelle(double la, double lo) => ((long)Math.Floor(la / G), (long)Math.Floor(lo / G));
        foreach (var e in elemente.Where(e => e.Typ == "way" && Gewaessernetz.Arten.Contains(e.Merkmale.GetValueOrDefault("waterway") ?? "")))
        {
            for (var i = 1; i < e.Geometrie.Count; i++)
            {
                var (a, b) = (e.Geometrie[i - 1], e.Geometrie[i]);
                var k = abschnitte.Count;
                abschnitte.Add((a, b, e.Merkmale.GetValueOrDefault("name")));
                for (var la = Math.Min(a.Breite, b.Breite); la <= Math.Max(a.Breite, b.Breite) + G; la += G)
                {
                    for (var lo = Math.Min(a.Laenge, b.Laenge); lo <= Math.Max(a.Laenge, b.Laenge) + G; lo += G)
                    {
                        var z = Zelle(la, lo);
                        if (!raster.TryGetValue(z, out var liste))
                        {
                            raster[z] = liste = [];
                        }

                        if (liste.Count == 0 || liste[^1] != k)
                        {
                            liste.Add(k);
                        }
                    }
                }
            }
        }

        IEnumerable<int> Um(double la, double lo) => raster.TryGetValue(Zelle(la, lo), out var l) ? l : [];

        string? Naechstes(double la, double lo, double max)
        {
            (string? Name, double D)? best = null;
            var bd = max;
            var kx = Math.Cos(la * Math.PI / 180) * 111_320;
            var gesehen = new HashSet<int>();
            for (var i = -1; i <= 1; i++)
            {
                for (var j = -1; j <= 1; j++)
                {
                    foreach (var k in Um(la + (i * G), lo + (j * G)).Where(gesehen.Add))
                    {
                        var (a, b, nm) = abschnitte[k];
                        double ax = (a.Laenge - lo) * kx, ay = (a.Breite - la) * 111_320, bx = (b.Laenge - lo) * kx, by = (b.Breite - la) * 111_320;
                        double dx = bx - ax, dy = by - ay, l = (dx * dx) + (dy * dy);
                        var f = l > 0 ? Math.Clamp(-((ax * dx) + (ay * dy)) / l, 0, 1) : 0;
                        var d = Math.Sqrt(Math.Pow(ax + (f * dx), 2) + Math.Pow(ay + (f * dy), 2));
                        if (d < bd && (nm is not null || best is null))
                        {
                            bd = d;
                            best = (nm, d);
                        }
                    }
                }
            }

            return best?.Name;
        }

        bool Kreuzt(IReadOnlyList<Punkt> pts)
        {
            for (var i = 1; i < pts.Count; i++)
            {
                var (a, b) = (pts[i - 1], pts[i]);
                var mitte = new Punkt((a.Breite + b.Breite) / 2, (a.Laenge + b.Laenge) / 2);
                var ks = Um(a.Breite, a.Laenge).Concat(Um(b.Breite, b.Laenge)).Concat(Um(mitte.Breite, mitte.Laenge)).Distinct();
                if (ks.Any(k => Geometrie.Schneiden(a, b, abschnitte[k].A, abschnitte[k].B)))
                {
                    return true;
                }
            }

            return false;
        }

        var ergebnis = new List<ObjektAmGewaesser>();
        foreach (var e in elemente)
        {
            if (Bestimmen(e.Merkmale, e.Typ == "way") is not { } art)
            {
                continue;
            }

            Rohgeometrie g;
            if (e.Typ is "node" or "relation")
            {
                if (e.Lage is not { } p)
                {
                    continue;
                }

                g = new Rohgeometrie("Point", [[p]]);
            }
            else
            {
                var cs = e.Geometrie;
                var geschlossen = cs.Count > 3 && cs[0] == cs[^1];
                g = geschlossen && Art(art)!.AlsFlaeche && e.Merkmale.GetValueOrDefault("area") != "no"
                    ? new Rohgeometrie("Polygon", [cs])
                    : new Rohgeometrie("LineString", [cs]);
            }

            var referenz = char.ToUpperInvariant(e.Typ[0]) + e.Id.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (Objekt(referenz, art, null, null, e.Merkmale, g) is not { } objekt)
            {
                continue;
            }

            if (art == "bridge" && !Kreuzt(objekt.Punkte ?? []))
            {
                continue;
            }

            if (Naechstes(objekt.Breite, objekt.Laenge, 100) is { } wasser)
            {
                objekt = objekt with { Gewaesser = Gewaessernetz.Kuerzen(wasser, 120) };
            }

            ergebnis.Add(objekt);
            if (ergebnis.Count > MaxJeKachel)
            {
                throw new InvalidOperationException("Zu viele Objekte im Ausschnitt");
            }
        }

        return ergebnis;
    }

    private static Punkt Gerundet(Punkt p) => new(Geometrie.Runden(p.Breite), Geometrie.Runden(p.Laenge));
}

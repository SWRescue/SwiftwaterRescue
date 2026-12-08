using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Tests;

public sealed class GeodatenDomainTests
{
    [Fact]
    public void Umkreis_rundet_und_baut_die_Abfrage_wie_bisher()
    {
        var a = Ausschnitt.Umkreis(5000.4, 46.9480049, 7.447449).Wert;

        Assert.Equal("[out:json][timeout:25];way(around:5000,46.94800,7.44745)[\"waterway\"~\"^(river|stream|canal)$\"];out geom;", a.OverpassAbfrage);
        Assert.Equal(Ausschnitt.Umkreis(5000, 46.948, 7.44745).Wert.Schluessel, a.Schluessel);
    }

    [Theory]
    [InlineData(50, 46, 7)]
    [InlineData(40_000, 46, 7)]
    [InlineData(1000, 91, 7)]
    public void Umkreis_ausserhalb_der_Grenzen_ist_ungueltig(double r, double b, double l) =>
        Assert.Equal("geodaten.umkreis_ungueltig", Ausschnitt.Umkreis(r, b, l).Fehler!.Code);

    [Theory]
    [InlineData(46, 7, 45, 8)]
    [InlineData(46, 7, 47.5, 8)]
    [InlineData(46, 7, 47, 9)]
    public void Rechteck_hoechstens_ein_Grad_mal_eineinhalb(double s, double w, double n, double o) =>
        Assert.False(Ausschnitt.Rechteck(s, w, n, o).IstErfolg);

    [Fact]
    public void Enthaelt_beruecksichtigt_den_Rand()
    {
        var a = Ausschnitt.Rechteck(46, 7, 46.1, 7.1).Wert;

        Assert.True(a.Enthaelt(new Punkt(46.05, 7.05), 0));
        Assert.False(a.Enthaelt(new Punkt(46.13, 7.05), 0));
        Assert.True(a.Enthaelt(new Punkt(46.13, 7.05), 5000));
    }

    [Fact]
    public void AusLinien_verbindet_gleiche_Punkte_und_vergibt_negative_IDs()
    {
        Punkt a = new(46, 7), b = new(46.01, 7.01), c = new(46.02, 7.0);
        var wege = Gewaessernetz.AusLinien(
        [
            new Gewaesserlinie(10, "river", "Aare", [[a, b]]),
            new Gewaesserlinie(null, "stream", null, [[b, c], [c, a]]),
            new Gewaesserlinie(11, "ditch", "Graben", [[a, c]]),
        ]);

        Assert.Equal(3, wege.Count);
        Assert.Equal(10, wege[0].Id);
        Assert.Equal(-1, wege[1].Id);
        Assert.Equal(-2, wege[2].Id);
        Assert.Equal(wege[0].Knoten[1], wege[1].Knoten[0]);
        Assert.Equal(wege[0].Knoten[0], wege[2].Knoten[1]);
    }

    [Theory]
    [InlineData("waterway=weir", false, "weir")]
    [InlineData("waterway=drop", false, "weir")]
    [InlineData("power=plant;plant:source=hydro", true, "plant")]
    [InlineData("canoe=put_in;egress", false, "slip")]
    [InlineData("whitewater=egress", false, "egress")]
    [InlineData("emergency=life_ring", false, "ring")]
    [InlineData("bridge=yes;highway=primary", true, "bridge")]
    [InlineData("bridge=yes;highway=primary", false, null)]
    [InlineData("bridge=no;highway=primary", true, null)]
    public void Bestimmen_wie_das_Skript_fuer_PostGIS(string merkmale, bool weg, string? art)
    {
        var t = new Dictionary<string, string>();
        string? letzter = null;
        foreach (var teil in merkmale.Split(';'))
        {
            var kv = teil.Split('=');
            if (kv.Length == 2)
            {
                t[kv[0]] = kv[1];
                letzter = kv[0];
            }
            else
            {
                t[letzter!] += ";" + teil;
            }
        }

        Assert.Equal(art, Objektarten.Bestimmen(t, weg));
    }

    [Fact]
    public void Objekt_als_Flaeche_liegt_in_der_Mitte_ohne_Schlusspunkt()
    {
        var o = Objektarten.Objekt("W1", "plant", null, null, new Dictionary<string, string> { ["name"] = "KW Mühleberg", ["foo"] = "x" },
            new Rohgeometrie("Polygon", [[new(46, 7), new(46, 7.002), new(46.002, 7.002), new(46.002, 7), new(46, 7)]]))!;

        Assert.Equal(4, o.Punkte!.Count);
        Assert.Equal(46.001, o.Breite, 6);
        Assert.Equal("KW Mühleberg", o.Name);
        Assert.False(o.Merkmale.ContainsKey("foo"));
    }

    [Fact]
    public void Overpass_Bruecken_nur_ueber_Gewaessern_und_mit_naechstem_Gewaesser()
    {
        var fluss = new OsmElement("way", 1, new Dictionary<string, string> { ["waterway"] = "river", ["name"] = "Aare" }, null, [new(46.0, 7.0), new(46.0, 7.01)]);
        var ueber = new OsmElement("way", 2, new Dictionary<string, string> { ["bridge"] = "yes", ["highway"] = "primary" }, null, [new(45.9995, 7.005), new(46.0005, 7.005)]);
        var daneben = new OsmElement("way", 3, new Dictionary<string, string> { ["bridge"] = "yes", ["highway"] = "primary" }, null, [new(46.01, 7.005), new(46.011, 7.005)]);
        var wehr = new OsmElement("node", 4, new Dictionary<string, string> { ["waterway"] = "weir" }, new Punkt(46.0003, 7.002), []);

        var objekte = Objektarten.AusOverpass([fluss, ueber, daneben, wehr]);

        Assert.Equal(["W2", "N4"], objekte.Select(o => o.Ref));
        Assert.All(objekte, o => Assert.Equal("Aare", o.Gewaesser));
    }

    [Fact]
    public void Kachel_und_Rechteck_passen_zusammen()
    {
        var (x, y) = Objektarten.KachelVon(46.95, 7.44);

        Assert.Equal((74, 469), (x, y));
        Assert.Equal((46.9, 7.4, 47.0, 7.5), Objektarten.Kachel(x, y));
    }
}

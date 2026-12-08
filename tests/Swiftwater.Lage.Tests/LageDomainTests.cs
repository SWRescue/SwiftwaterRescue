using Swiftwater.Lage.Domain;

namespace Swiftwater.Lage.Tests;

public sealed class LageDomainTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Distanz_Bern_Thun_rund_26_km()
    {
        var d = Geometrie.Distanz(new Koordinate(46.948, 7.4474), new Koordinate(46.758, 7.628));
        Assert.InRange(d, 25_000, 26_500);
    }

    [Theory]
    [InlineData(Form.Punkt, 2)]
    [InlineData(Form.Linie, 1)]
    [InlineData(Form.Bereich, 2)]
    public void Pruefen_verlangt_passende_Punktzahl(Form form, int anzahl) =>
        Assert.Equal("lage.punkte_anzahl", Geometrie.Pruefen(form, [.. Enumerable.Range(0, anzahl).Select(i => new Koordinate(46 + (i * 0.001), 7))]).Fehler!.Code);

    [Fact]
    public void Pruefen_weist_ungueltige_Koordinaten_ab() =>
        Assert.Equal("lage.koordinaten_ungueltig", Geometrie.Pruefen(Form.Punkt, [new Koordinate(double.NaN, 7)]).Fehler!.Code);

    [Fact]
    public void Mitte_eines_Bereichs_liegt_innen()
    {
        var m = Geometrie.Mitte(Form.Bereich, [new(46, 7), new(46, 7.01), new(46.01, 7.01), new(46.01, 7)]);
        Assert.Equal(46.005, m.Breite, 4);
        Assert.Equal(7.005, m.Laenge, 4);
    }

    [Fact]
    public void Markierung_ohne_Name_nimmt_den_Symbolnamen()
    {
        var symbol = Kataloge.Symbole[0];
        var m = Markierung.Setzen(Guid.NewGuid(), Form.Punkt, "  ", null, symbol, [new(46.9, 7.4)], Guid.NewGuid(), Jetzt).Wert;

        Assert.Equal(symbol.Name, m.Name);
        Assert.Equal(Markierung.StandardFarbe, m.Farbe);
    }

    [Fact]
    public void Symbol_nur_bei_Punkten() =>
        Assert.Equal("lage.symbol_nur_punkt",
            Markierung.Setzen(Guid.NewGuid(), Form.Linie, "x", null, Kataloge.Symbole[0], [new(46.9, 7.4), new(46.91, 7.4)], Guid.NewGuid(), Jetzt).Fehler!.Code);

    [Fact]
    public void Pls_mit_Alarmzeit_speichert_keine_Zeit()
    {
        var lage = Einsatzlage.Neu(Guid.NewGuid());
        var alarm = Jetzt.AddHours(-1);

        Assert.True(lage.PlsSetzen(46.123456789, 7.1, alarm, alarm, Jetzt).IstErfolg);
        Assert.Null(lage.PlsZeit);
        Assert.Equal(46.1234568, lage.PlsBreite);
        Assert.True(lage.PlsSetzen(46.1, 7.1, alarm.AddMinutes(-30), alarm, Jetzt).IstErfolg);
        Assert.Equal(alarm.AddMinutes(-30), lage.PlsZeit);
    }

    [Theory]
    [InlineData(-8 * 24 * 60)]
    [InlineData(10)]
    public void Pls_Zeit_hoechstens_7_Tage_zurueck_und_5_Minuten_voraus(int minuten) =>
        Assert.Equal("lage.pls_zeit_ungueltig", Einsatzlage.Neu(Guid.NewGuid()).PlsSetzen(46, 7, Jetzt.AddMinutes(minuten), Jetzt, Jetzt).Fehler!.Code);

    [Theory]
    [InlineData(0)]
    [InlineData(15.01)]
    [InlineData(double.NaN)]
    public void Fliessgeschwindigkeit_zwischen_0_und_15(double v) =>
        Assert.False(Einsatzlage.Neu(Guid.NewGuid()).FliessgeschwindigkeitSetzen(v, null).IstErfolg);

    [Fact]
    public void Sperre_ausnehmen_meldet_nur_Aenderungen()
    {
        var lage = Einsatzlage.Neu(Guid.NewGuid());
        var id = Guid.NewGuid();

        Assert.True(lage.SperreAusnehmen(id, true));
        Assert.False(lage.SperreAusnehmen(id, true));
        Assert.True(lage.SperreAusnehmen(id, false));
        Assert.Empty(lage.SperrenAus);
    }

    [Theory]
    [InlineData(46.9, 7.4, 10d, false, true)]
    [InlineData(46.9, 7.4, 51d, false, false)]
    [InlineData(46.9, 7.4, null, false, true)]
    [InlineData(46.9, 7.4, 5d, true, false)]
    [InlineData(0, 0, 5d, false, false)]
    public void Absuche_zaehlt_nur_genaue_automatische_Meldungen(double b, double l, double? gen, bool manuell, bool erwartet) =>
        Assert.Equal(erwartet, Absuche.Zaehlt(b, l, gen, manuell));

    [Fact]
    public void Rasterzelle_auf_vier_Stellen()
    {
        Assert.Equal("46.9001,7.4000", Absuche.Zelle(46.90005, 7.39996).Schluessel);
        Assert.Equal("-0.5000,-7.1235", Absuche.Zelle(-0.5, -7.12345).Schluessel);
    }

    [Theory]
    [InlineData("123:4", true)]
    [InlineData("-123:0", true)]
    [InlineData("12a:4", false)]
    [InlineData("1:1234567", false)]
    [InlineData(null, false)]
    public void Abschnittschluessel(string? s, bool gueltig) => Assert.Equal(gueltig, Absuche.AbschnittGueltig(s));

    [Fact]
    public void Abgleich_erkennt_Verschiebung_Name_und_Entfernung()
    {
        var q = new Quellstand("N1", "weir", "Wehr A", "Aare", new Dictionary<string, string> { ["weir"] = "yes" }, 46.9, 7.4, null, false);
        var s = FesterStandort.Anlegen(new StandortAngaben("Wehr A", null, null, null, Form.Punkt, [new(46.9, 7.4)], true, null, null, null), [q], Jetzt).Wert;

        s.Abgleichen([q with { Name = "Wehr B", Breite = 46.901 }], Jetzt.AddDays(2));
        Assert.Equal(Quellenstatus.Geaendert, s.QuelleStatus);
        var a = Assert.Single(s.Abweichungen);
        Assert.Equal("Wehr B", a.NeuerName);
        Assert.InRange(a.Verschoben!.Value, 100, 120);

        s.AbweichungBestaetigen();
        Assert.Equal(Quellenstatus.Aktuell, s.QuelleStatus);
        Assert.Equal("Wehr B", s.Quelle[0].Name);

        s.Abgleichen([null], Jetzt.AddDays(4));
        Assert.Equal(Quellenstatus.Entfernt, s.QuelleStatus);
    }

    [Fact]
    public void Ungueltige_Quelle_wird_abgewiesen()
    {
        var q = new Quellstand("Z1", "weir", "x", null, new Dictionary<string, string>(), 46.9, 7.4, null, false);
        Assert.Equal("lage.quelle_ungueltig",
            FesterStandort.Anlegen(new StandortAngaben("x", null, null, null, Form.Punkt, [new(46.9, 7.4)], true, null, null, null), [q], Jetzt).Fehler!.Code);
    }

    [Fact]
    public void Kartenwahl_je_Typ_und_ohne_eigene_Karte()
    {
        var e = Lageeinstellungen.Neu();
        var typ = Guid.NewGuid();
        var alle = Kataloge.Kartenanbieter.Select(k => k.Schluessel).ToList();
        Assert.True(e.KarteAendern(new KarteAngaben(alle, alle, "swisstopo", [new TypKarten(typ, ["swisstopo"], "osm")], "lv95", 10, ["sz"], [], true)).IstErfolg);

        var (karten, standard) = e.KartenFuer(typ, false);
        Assert.DoesNotContain("swisstopo", karten);
        Assert.DoesNotContain(Kataloge.EigeneKarte, karten);
        Assert.Equal("osm", standard);
        Assert.Equal("swisstopo", e.KartenFuer(null, true).Standard);
        Assert.Contains(Kataloge.EigeneKarte, e.KartenFuer(null, true).Karten);
    }

    [Fact]
    public void Karte_Standard_muss_eingeschaltet_sein() =>
        Assert.Equal("lage.karte_standard",
            Lageeinstellungen.Neu().KarteAendern(new KarteAngaben(["osm"], [], "swisstopo", [], "lv95", 10, [], [], true)).Fehler!.Code);

    [Fact]
    public void Funktionen_pruefen_Grenzen()
    {
        var e = Lageeinstellungen.Neu();
        Assert.Equal("lage.navigation_standard", e.FunktionenAendern(["google"], "google", [], 30, 2).Fehler!.Code);
        Assert.Equal("lage.absuche_ungueltig", e.FunktionenAendern([], "google", [], 201, 2).Fehler!.Code);
        Assert.True(e.FunktionenAendern([], "waze", [30, 10, 10], 0, 48).IstErfolg);
        Assert.Equal([10, 30], e.Vergleichsgeschwindigkeiten);
    }
}

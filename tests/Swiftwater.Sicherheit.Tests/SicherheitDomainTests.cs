using Swiftwater.Sicherheit.Domain;

namespace Swiftwater.Sicherheit.Tests;

public sealed class SicherheitDomainTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(null, 15)]
    [InlineData(3.0, 15)]
    [InlineData(5.0, 20)]
    [InlineData(12.0, 30)]
    [InlineData(19.9, 45)]
    [InlineData(25.0, 60)]
    public void Richtwert_nach_Temperaturstufe(double? grad, int minuten) =>
        Assert.Equal(minuten * 60, Wasserzeitvorgaben.Vorgabe.RichtwertS(Wasserzeitvorgaben.Nass, grad));

    [Fact]
    public void Warnstufe_mit_Vorwarnung()
    {
        var v = Wasserzeitvorgaben.Vorgabe;
        Assert.Equal(0, v.Warnstufe(TimeSpan.FromMinutes(10), 20 * 60));
        Assert.Equal(1, v.Warnstufe(TimeSpan.FromMinutes(15), 20 * 60));
        Assert.Equal(2, v.Warnstufe(TimeSpan.FromMinutes(20), 20 * 60));
    }

    [Fact]
    public void Vorgaben_pruefen_Minuten_je_Stufe()
    {
        var falsch = Wasserzeitvorgaben.Vorgabe with { Baender = [5, 10] };
        Assert.Equal("sicherheit.minuten", falsch.Pruefen().Fehler!.Code);

        var alleAus = Wasserzeitvorgaben.Vorgabe with { Aus = Wasserzeitvorgaben.Kaelteschutze };
        Assert.Equal("sicherheit.kaelteschutz_aus", alleAus.Pruefen().Fehler!.Code);

        var standardAus = (Wasserzeitvorgaben.Vorgabe with { Aus = [Wasserzeitvorgaben.Nass] }).Pruefen();
        Assert.True(standardAus.IstErfolg);
        Assert.Equal(Wasserzeitvorgaben.Ohne, standardAus.Wert.Standard);
    }

    [Fact]
    public void Kaelteschutz_Vorrang()
    {
        var v = Wasserzeitvorgaben.Vorgabe;
        var person = Kaelteschutzvorgabe.Neu(Guid.NewGuid());
        Assert.Equal(Wasserzeitvorgaben.Nass, Wasserzeitregel.Kaelteschutz(v, null, null));
        person.Verwendet(Wasserzeitvorgaben.Ohne);
        Assert.Equal(Wasserzeitvorgaben.Ohne, Wasserzeitregel.Kaelteschutz(v, null, person));
        person.VorgabeSetzen(Wasserzeitvorgaben.Trocken);
        Assert.Equal(Wasserzeitvorgaben.Trocken, Wasserzeitregel.Kaelteschutz(v, null, person));
        Assert.Equal(Wasserzeitvorgaben.Nass, Wasserzeitregel.Kaelteschutz(v, Wasserzeitvorgaben.Nass, person));
    }

    [Fact]
    public void Notruf_nahe_erreicht_Leitung_und_Umkreis()
    {
        var ausloesend = Guid.NewGuid();
        var n = Notruf.Ausloesen(Guid.NewGuid(), ausloesend, 46.95, 7.45, Jetzt).Wert;
        var leitung = new Kraft(Guid.NewGuid(), true, 47.5, 8.5);
        var nahe = new Kraft(Guid.NewGuid(), false, 46.951, 7.451);
        var weit = new Kraft(Guid.NewGuid(), false, 47.5, 8.5);
        var ohneOrt = new Kraft(Guid.NewGuid(), false, null, null);
        var selbst = new Kraft(ausloesend, true, 46.95, 7.45);

        var empfaenger = Notrufregel.Empfaenger(Notrufvorgaben.Standard, n, [leitung, nahe, weit, ohneOrt, selbst]);

        Assert.Equal([leitung.KontoId, nahe.KontoId, ohneOrt.KontoId], empfaenger);
        Assert.Equal([leitung.KontoId], Notrufregel.Empfaenger(Notrufvorgaben.Standard with { Empfaenger = "leitung" }, n, [leitung, nahe, selbst]));
    }

    [Fact]
    public void Notruf_quittieren_einmal_und_nicht_selbst()
    {
        var person = Guid.NewGuid();
        var n = Notruf.Ausloesen(Guid.NewGuid(), person, 46.9, 7.4, Jetzt).Wert;

        Assert.Equal("sicherheit.notruf_eigener", n.Quittieren(person, Jetzt).Fehler!.Code);
        Assert.True(n.Quittieren(Guid.NewGuid(), Jetzt).Wert);
        Assert.False(n.Quittieren(Guid.NewGuid(), Jetzt).Wert);
        Assert.True(n.Beenden(person, Jetzt));
        Assert.False(n.Laeuft);
        Assert.Equal("sicherheit.notruf_beendet", n.Quittieren(Guid.NewGuid(), Jetzt).Fehler!.Code);
    }

    [Fact]
    public void Totmann_ueberwacht_nur_mit_geteiltem_Standort()
    {
        var option = Guid.NewGuid();
        var v = Totmannvorgaben.Vorgabe with { Optionen = [option] };
        Assert.Equal("option", Totmannregel.Grund(v, null, option, true, false));
        Assert.Null(Totmannregel.Grund(v, null, option, false, true));
        Assert.Equal("wasser", Totmannregel.Grund(v, null, Guid.NewGuid(), true, true));
        Assert.Null(Totmannregel.Grund(v with { Wasser = false }, null, Guid.NewGuid(), true, true));
    }

    [Fact]
    public void Stillstand_unter_Schwelle()
    {
        var z = Einsatzkraftzustand.Neu(Guid.NewGuid(), Guid.NewGuid());
        var v = Totmannvorgaben.Vorgabe;
        Assert.True(z.Standort(46.9, 7.4, 5, false, v, Jetzt));
        Assert.False(z.Standort(46.90005, 7.4, 5, false, v, Jetzt.AddMinutes(1)));
        Assert.True(z.Standort(46.9, 7.4, 5, true, v, Jetzt.AddMinutes(2)));
        Assert.True(z.Standort(46.901, 7.4, 5, false, v, Jetzt.AddMinutes(3)));
    }

    [Fact]
    public void Automatische_Wasserzeit_nach_Verweildauer()
    {
        var z = Einsatzkraftzustand.Neu(Guid.NewGuid(), Guid.NewGuid());
        var v = Wasserzeitvorgaben.Vorgabe;
        Assert.Null(z.Wasser(true, false, false, v, Jetzt));
        Assert.Equal("start", z.Wasser(true, false, false, v, Jetzt.AddSeconds(60)));
        Assert.Null(z.Wasser(false, true, true, v, Jetzt.AddSeconds(70)));
        Assert.Equal("stopp", z.Wasser(false, true, true, v, Jetzt.AddSeconds(190)));
    }

    [Fact]
    public void Temperatur_von_Hand_geht_vor()
    {
        var s = Einsatzsicherheit.Neu(Guid.NewGuid());
        Assert.True(s.Gemessen(true, 8, "Aare, Bern", Jetzt, Jetzt));
        Assert.Equal(8, s.Grad);
        Assert.True(s.GradSetzen(14, Jetzt).IstErfolg);
        Assert.Equal(14, s.Grad);
        Assert.Equal("sicherheit.temperatur", s.GradSetzen(40, Jetzt).Fehler!.Code);
        Assert.False(s.AbrufFaellig(Jetzt.AddMinutes(5)));
        Assert.True(s.AbrufFaellig(Jetzt.AddMinutes(11)));
    }
}

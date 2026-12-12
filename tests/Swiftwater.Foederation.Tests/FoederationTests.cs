using System.Text.Json.Nodes;
using Swiftwater.Foederation.Application;
using Swiftwater.Foederation.Domain;

namespace Swiftwater.Foederation.Tests;

public sealed class SignaturTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Neuer_Schluessel_hat_das_Format_und_eine_Kennung_aus_16_Zeichen()
    {
        var s = Signatur.NeuerSchluessel();
        Assert.True(Signatur.SchluesselGueltig(s));
        Assert.StartsWith("swf1_", s, StringComparison.Ordinal);
        Assert.Equal(53, s.Length);
        Assert.Equal(16, Signatur.Kid(s).Length);
        Assert.NotEqual(s, Signatur.NeuerSchluessel());
    }

    [Theory]
    [InlineData("")]
    [InlineData("swf1_123")]
    [InlineData("swf2_0123456789abcdef0123456789abcdef0123456789abcdef")]
    [InlineData("swf1_0123456789ABCDEF0123456789abcdef0123456789abcdef")]
    public void Ungueltige_Schluessel_werden_erkannt(string s) => Assert.False(Signatur.SchluesselGueltig(s));

    [Fact]
    public void Signatur_gilt_nur_fuer_genau_diese_Anfrage()
    {
        var s = Signatur.NeuerSchluessel();
        var ts = Jetzt.ToUnixTimeSeconds();
        var n = Signatur.NeuerEinmalwert();
        var sig = Signatur.Berechnen(s, ts, n, "hello", "{\"a\":1}");
        Assert.True(Signatur.Pruefen(s, ts, n, "hello", "{\"a\":1}", sig));
        Assert.False(Signatur.Pruefen(s, ts, n, "hello", "{\"a\":2}", sig));
        Assert.False(Signatur.Pruefen(s, ts + 1, n, "hello", "{\"a\":1}", sig));
        Assert.False(Signatur.Pruefen(s, ts, Signatur.NeuerEinmalwert(), "hello", "{\"a\":1}", sig));
        Assert.False(Signatur.Pruefen(s, ts, n, "start", "{\"a\":1}", sig));
        Assert.False(Signatur.Pruefen(Signatur.NeuerSchluessel(), ts, n, "hello", "{\"a\":1}", sig));
        Assert.False(Signatur.Pruefen(s, ts, n, "hello", "{\"a\":1}", string.Empty));
    }

    [Fact]
    public void Zeitfenster_ist_zwei_Minuten_in_beide_Richtungen()
    {
        var ts = Jetzt.ToUnixTimeSeconds();
        Assert.True(Signatur.ImFenster(ts - 120, Jetzt));
        Assert.True(Signatur.ImFenster(ts + 120, Jetzt));
        Assert.False(Signatur.ImFenster(ts - 121, Jetzt));
        Assert.False(Signatur.ImFenster(ts + 121, Jetzt));
    }

    [Theory]
    [InlineData("hello", true)]
    [InlineData("einsatz/lage", true)]
    [InlineData("/hello", false)]
    [InlineData("Hello", false)]
    [InlineData("../x", false)]
    [InlineData("", false)]
    public void Routen_sind_eingeschraenkt(string route, bool gueltig) => Assert.Equal(gueltig, Signatur.RouteGueltig(route));
}

public sealed class PartnerTests
{
    [Theory]
    [InlineData("https://swiftwater.example.ch", true)]
    [InlineData("https://swiftwater.example.ch/unter/", true)]
    [InlineData("http://localhost:5000", true)]
    [InlineData("http://127.0.0.1", true)]
    [InlineData("http://swiftwater.example.ch", false)]
    [InlineData("https://swiftwater.example.ch?x=1", false)]
    [InlineData("https://nutzer:pw@swiftwater.example.ch", false)]
    [InlineData("ftp://swiftwater.example.ch", false)]
    [InlineData("swiftwater.example.ch", false)]
    public void Adresse_nur_https_ausser_lokal(string adresse, bool gueltig)
    {
        var r = Partner.Neu("Partner", Partnerart.Extern, adresse, "partner", "eigene");
        Assert.Equal(gueltig, r.IstErfolg);
        if (!gueltig)
        {
            Assert.Equal("foederation.adresse", r.Fehler!.Code);
        }
    }

    [Fact]
    public void Ampel_des_stillen_Tests()
    {
        var jetzt = DateTimeOffset.UnixEpoch;
        var aussen = Partner.Neu("Partner", Partnerart.Extern, "https://p.example.ch/", "partner", "eigene").Wert;
        Assert.Equal(Partnerampel.Rot, aussen.Ampel);

        var p = Partner.Neu("Nachbar", Partnerart.Intern, string.Empty, "nachbar", "eigene").Wert;
        Assert.Equal(Partnerampel.Gelb, p.Ampel);
        p.Ergebnis(jetzt, "foederation.verbindung", null);
        Assert.Equal(Partnerampel.Rot, p.Ampel);
        p.Ergebnis(jetzt, null, new Partnerinfo("N", "1", [], [], jetzt, 0));
        Assert.Equal(Partnerampel.Gelb, p.Ampel);
        p.Ergebnis(jetzt, null, new Partnerinfo("N", "1", [], [], jetzt, 2));
        Assert.Equal(Partnerampel.Gruen, p.Ampel);
        p.Aendern("Nachbar", string.Empty, "nachbar", "eigene", false);
        Assert.Null(p.Ampel);

        var e = Foederationseinstellung.Neu();
        Assert.True(e.Faellig(jetzt));
        e.Getestet(jetzt);
        Assert.False(e.Faellig(jetzt.AddHours(23)));
        Assert.True(e.Faellig(jetzt.AddHours(24)));
        e.Setzen(false);
        Assert.False(e.Faellig(jetzt.AddDays(3)));
    }

    [Fact]
    public void Interner_Partner_braucht_keine_Adresse_und_keinen_Schluessel_und_nie_sich_selbst()
    {
        var p = Partner.Neu("Nachbar", Partnerart.Intern, "egal", "nachbar", "eigene").Wert;
        Assert.Equal(string.Empty, p.Adresse);
        Assert.True(p.Bereit);
        Assert.Equal("foederation.schluessel_intern", p.SchluesselSetzen("x", "y").Fehler!.Code);
        Assert.Equal("foederation.selbst", Partner.Neu("Ich", Partnerart.Intern, string.Empty, "eigene", "eigene").Fehler!.Code);
    }

    [Fact]
    public void Externer_Partner_ist_erst_mit_Schluessel_bereit_und_gesperrt_nie()
    {
        var p = Partner.Neu("Partner", Partnerart.Extern, "https://p.example.ch/", "Partner", "eigene").Wert;
        Assert.Equal("https://p.example.ch", p.Adresse);
        Assert.Equal("partner", p.Kennung);
        Assert.False(p.Bereit);
        p.SchluesselSetzen("geschuetzt", "0123456789abcdef");
        Assert.True(p.Bereit);
        p.Aendern("Partner", "https://p.example.ch", "partner", "eigene", aktiv: false);
        Assert.False(p.Bereit);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-a")]
    [InlineData("a b")]
    public void Kennung_wird_geprueft(string kennung) =>
        Assert.Equal("foederation.kennung", Partner.Neu("P", Partnerart.Intern, string.Empty, kennung, "eigene").Fehler!.Code);

    [Fact]
    public void Freigaben_alle_oder_ausgewaehlte_Gruppen_und_nur_bekannte_Typen()
    {
        var typ = Guid.NewGuid();
        var gruppe = Guid.NewGuid();
        var p = Partner.Neu("P", Partnerart.Intern, string.Empty, "p", "eigene").Wert;

        Assert.True(p.FreigabenSetzen(false, [gruppe, gruppe], [new("t1", typ), new("t1", typ), new(" ", typ)], [typ]).IstErfolg);
        Assert.True(p.DarfAufbieten(gruppe));
        Assert.False(p.DarfAufbieten(Guid.NewGuid()));
        Assert.Single(p.Gruppen);
        Assert.Single(p.Typen);
        Assert.Equal(typ, p.EigenerTyp("t1"));
        Assert.Null(p.EigenerTyp("t2"));

        Assert.True(p.FreigabenSetzen(true, [gruppe], [], [typ]).IstErfolg);
        Assert.Empty(p.Gruppen);
        Assert.True(p.DarfAufbieten(Guid.NewGuid()));

        Assert.Equal("foederation.typ", p.FreigabenSetzen(true, [], [new("t1", Guid.NewGuid())], [typ]).Fehler!.Code);
    }

    [Fact]
    public void Antwort_von_hello_wird_begrenzt_gelesen()
    {
        var stand = DateTimeOffset.UnixEpoch;
        var info = Begruessung.Lesen(
            JsonNode.Parse("""{"name":"Partner","version":"1.2.3","typen":[{"id":"a","name":"Einsatz"},{"id":"","name":"leer"},{"x":1}],"gruppen":[{"id":"g","name":"Gruppe"}]}"""),
            stand)!;
        Assert.Equal("Partner", info.Name);
        Assert.Equal("1.2.3", info.Version);
        Assert.Single(info.Typen);
        Assert.Equal("g", Assert.Single(info.Gruppen).Id);
        Assert.Null(Begruessung.Lesen(JsonNode.Parse("[]"), stand));
    }
}

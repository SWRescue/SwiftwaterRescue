using Swiftwater.Identitaet.Domain.Richtlinien;

namespace Swiftwater.Identitaet.Tests;

public sealed class PasswortregelnTests
{
    [Theory]
    [InlineData("kurz", "passwort.zu_kurz")]
    [InlineData("anna.muster", "passwort.benutzername")]
    [InlineData("ANNA.MUSTER", "passwort.benutzername")]
    [InlineData("password123", "passwort.haeufig")]
    [InlineData("aaaaaaaaaaaa", "passwort.haeufig")]
    [InlineData("", "passwort.leer")]
    public void Standard_lehnt_schwache_Passwoerter_ab(string passwort, string code)
    {
        var ergebnis = Passwortregeln.Standard.Pruefen(passwort, "anna.muster");

        Assert.Equal(code, ergebnis.Fehler?.Code);
    }

    [Fact]
    public void Standard_akzeptiert_ein_langes_Passwort()
    {
        Assert.True(Passwortregeln.Standard.Pruefen("Fluss-Rettung-2026", "anna").IstErfolg);
    }

    [Fact]
    public void Zeichenarten_und_verbotene_Begriffe_werden_geprueft()
    {
        var regeln = Passwortregeln.Standard with { Zeichenarten = 3, VerboteneBegriffe = ["seerettung"] };

        Assert.Equal("passwort.zeichenarten", regeln.Pruefen("nurkleinbuchstaben", "x").Fehler?.Code);
        Assert.Equal("passwort.verbotener_begriff", regeln.Pruefen("Meine-SeeRettung-1", "x").Fehler?.Code);
        Assert.True(regeln.Pruefen("Gross-klein-123", "x").IstErfolg);
    }

    [Fact]
    public void Strengste_Regel_mehrerer_Organisationen_gilt()
    {
        var a = Passwortregeln.Standard with { MinLaenge = 12, VerboteneBegriffe = ["alpha"] };
        var b = Passwortregeln.Standard with { MinLaenge = 8, Zeichenarten = 2, VerboteneBegriffe = ["beta"] };

        var strengste = Passwortregeln.Strengste([a, b]);

        Assert.Equal(12, strengste.MinLaenge);
        Assert.Equal(2, strengste.Zeichenarten);
        Assert.Contains("alpha", strengste.VerboteneBegriffe);
        Assert.Contains("beta", strengste.VerboteneBegriffe);
    }

    [Fact]
    public void Bereinigt_begrenzt_unsinnige_Werte()
    {
        var bereinigt = (Passwortregeln.Standard with { MinLaenge = 1, Zeichenarten = 9, VerboteneBegriffe = ["  ab ", "LANG genug"] }).Bereinigt();

        Assert.Equal(4, bereinigt.MinLaenge);
        Assert.Equal(4, bereinigt.Zeichenarten);
        Assert.Equal(["lang genug"], bereinigt.VerboteneBegriffe);
    }
}

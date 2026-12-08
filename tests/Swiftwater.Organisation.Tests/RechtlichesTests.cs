using Swiftwater.Organisation.Domain.Einstellungen;

namespace Swiftwater.Organisation.Tests;

public sealed class RechtlichesTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static RechtlicheWerte Werte(string? name = "SLRG Muster", string? logo = null, string? zusatz = null) =>
        new(name, " Seeweg 1\n3000 Bern ", "info@example.ch", null, "  ", null, zusatz, null, logo);

    [Fact]
    public void Speichert_getrimmt_und_leere_als_null()
    {
        var r = RechtlicheAngaben.Standard();
        Assert.True(r.Aendern(Werte(), Jetzt).IstErfolg);
        Assert.Equal("Seeweg 1\n3000 Bern", r.Adresse);
        Assert.Null(r.Datenschutzkontakt);
        Assert.Equal(Jetzt, r.Geaendert);
    }

    [Theory]
    [InlineData("data:image/png;base64,iVBORw0KGgo=", true)]
    [InlineData("data:image/webp;base64,UklGRg==", true)]
    [InlineData("data:image/svg+xml;base64,PHN2Zz4=", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:image/png;base64,abc\"onerror=x", false)]
    public void Logo_nur_als_Bild(string logo, bool gueltig)
    {
        var r = RechtlicheAngaben.Standard();
        var e = r.Aendern(Werte(logo: logo), Jetzt);
        Assert.Equal(gueltig, e.IstErfolg);
        if (!gueltig)
        {
            Assert.Equal("rechtliches.logo_ungueltig", e.Fehler!.Code);
            Assert.Null(r.Logo);
        }
    }

    [Fact]
    public void Zu_lange_Texte_werden_abgelehnt()
    {
        var r = RechtlicheAngaben.Standard();
        Assert.Equal("rechtliches.zu_lang", r.Aendern(Werte(zusatz: new string('x', RechtlicheAngaben.LangMax + 1)), Jetzt).Fehler!.Code);
        Assert.Equal("rechtliches.zu_lang", r.Aendern(Werte(name: new string('x', RechtlicheAngaben.KurzMax + 1)), Jetzt).Fehler!.Code);
    }
}

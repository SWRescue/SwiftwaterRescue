using Swiftwater.Plattform.Domain.Mandanten;

namespace Swiftwater.Plattform.Tests;

public sealed class MandantKennungTests
{
    [Theory]
    [InlineData("sg-bern", "sg-bern")]
    [InlineData(" SLRG-Zuerich ", "slrg-zuerich")]
    [InlineData("a1", "a1")]
    public void Gueltige_Kennungen_werden_klein_geschrieben(string eingabe, string erwartet)
    {
        var ergebnis = MandantKennung.Lesen(eingabe);

        Assert.True(ergebnis.IstErfolg);
        Assert.Equal(erwartet, ergebnis.Wert.Wert);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a")]
    [InlineData("-bern")]
    [InlineData("bern-")]
    [InlineData("zürich")]
    [InlineData("sg bern")]
    [InlineData("sg_bern")]
    [InlineData("a12345678901234567890123456789012345678901")]
    public void Ungueltige_Kennungen_werden_abgelehnt(string? eingabe)
    {
        var ergebnis = MandantKennung.Lesen(eingabe);

        Assert.False(ergebnis.IstErfolg);
        Assert.Equal("mandant.kennung_ungueltig", ergebnis.Fehler.Code);
    }

    [Theory]
    [InlineData("api")]
    [InlineData("www")]
    [InlineData("Admin")]
    public void Reservierte_Kennungen_werden_abgelehnt(string eingabe)
    {
        var ergebnis = MandantKennung.Lesen(eingabe);

        Assert.False(ergebnis.IstErfolg);
        Assert.Equal("mandant.kennung_reserviert", ergebnis.Fehler.Code);
    }
}

using Swiftwater.Plattform.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Tests;

public sealed class SpracheTests
{
    [Theory]
    [InlineData("de", "de")]
    [InlineData("fr-CH", "fr")]
    [InlineData(" IT ", "it")]
    [InlineData("en-GB", "en")]
    public void Lesen_erkennt_unterstuetzte_Sprachen(string eingabe, string code)
    {
        var ergebnis = Sprache.Lesen(eingabe);

        Assert.True(ergebnis.IstErfolg);
        Assert.Equal(code, ergebnis.Wert.Code);
    }

    [Theory]
    [InlineData("rm")]
    [InlineData("")]
    [InlineData(null)]
    public void Lesen_unbekannte_Sprache_ergibt_Validierungsfehler(string? eingabe)
    {
        var ergebnis = Sprache.Lesen(eingabe);

        Assert.False(ergebnis.IstErfolg);
        Assert.Equal(FehlerArt.Validierung, ergebnis.Fehler.Art);
        Assert.Equal("sprache.unbekannt", ergebnis.Fehler.Code);
    }

    [Fact]
    public void Deutsch_ist_Standardsprache()
    {
        Assert.Same(Sprache.Deutsch, Sprache.Alle[0]);
    }
}

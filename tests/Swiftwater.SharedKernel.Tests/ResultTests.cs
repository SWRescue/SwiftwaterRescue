namespace Swiftwater.SharedKernel.Tests;

public sealed class ResultTests
{
    [Fact]
    public void Erfolg_hat_Wert_und_keinen_Fehler()
    {
        Result<int> ergebnis = 42;

        Assert.True(ergebnis.IstErfolg);
        Assert.Null(ergebnis.Fehler);
        Assert.Equal(42, ergebnis.Wert);
    }

    [Fact]
    public void Fehlschlag_hat_Fehler_und_Wert_wirft()
    {
        Result<int> ergebnis = Fehler.NichtGefunden("test.fehlt", "Fehlt");

        Assert.False(ergebnis.IstErfolg);
        Assert.Equal("test.fehlt", ergebnis.Fehler.Code);
        Assert.Equal(FehlerArt.NichtGefunden, ergebnis.Fehler.Art);
        Assert.Throws<InvalidOperationException>(() => ergebnis.Wert);
    }

    [Fact]
    public void Fehlschlag_ohne_Fehler_ist_nicht_erlaubt()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Fehlschlag(null!));
    }
}

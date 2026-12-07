using Swiftwater.Identitaet.Domain.Konten;

namespace Swiftwater.Identitaet.Tests;

public sealed class ProfilbildTests
{
    // Kleinstes gültiges PNG (1×1 Pixel)
    private const string Png = "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    [Fact]
    public void Gueltiges_Png_wird_angenommen()
    {
        Assert.Equal(Png, Profilbild.Pruefen(Png).Wert);
    }

    [Fact]
    public void Leeres_Bild_entfernt_das_Profilbild()
    {
        Assert.Null(Profilbild.Pruefen("").Wert);
    }

    [Theory]
    [InlineData("data:image/svg+xml;base64,PHN2Zz48L3N2Zz4=")]
    [InlineData("data:image/jpeg;base64,iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==")]
    [InlineData("https://example.com/bild.png")]
    [InlineData("data:image/png;base64,nicht base64!")]
    public void Ungueltige_Bilder_werden_abgelehnt(string bild)
    {
        Assert.False(Profilbild.Pruefen(bild).IstErfolg);
    }

    [Fact]
    public void Zu_grosses_Bild_wird_abgelehnt()
    {
        Assert.Equal("profilbild.zu_gross", Profilbild.Pruefen(Png + new string('A', Profilbild.MaxLaenge)).Fehler?.Code);
    }
}

using Swiftwater.Plattform.Domain.Mandanten;
using Swiftwater.SharedKernel;

namespace Swiftwater.Plattform.Tests;

public sealed class MandantTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Neuer_Mandant_ist_aktiv_und_in_der_gemeinsamen_Datenbank()
    {
        var mandant = Mandant.Anlegen("sg-bern", "  Rettungsgruppe Bern ", Jetzt).Wert;

        Assert.True(mandant.IstAktiv);
        Assert.Equal("Rettungsgruppe Bern", mandant.Name);
        Assert.Null(mandant.EigeneVerbindung);
        Assert.Equal(Verbindungen.System, mandant.Verbindungsname);
        Assert.Equal(Jetzt, mandant.ErstelltAm);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Name_ist_Pflicht(string? name)
    {
        var ergebnis = Mandant.Anlegen("sg-bern", name, Jetzt);

        Assert.Equal("mandant.name_ungueltig", ergebnis.Fehler?.Code);
    }

    [Fact]
    public void Sperren_und_Entsperren()
    {
        var mandant = Mandant.Anlegen("sg-bern", "Bern", Jetzt).Wert;

        mandant.Sperren();
        Assert.False(mandant.IstAktiv);

        mandant.Entsperren();
        Assert.True(mandant.IstAktiv);
    }

    [Fact]
    public void Eigene_Datenbank_zuweisen_und_zuruecknehmen()
    {
        var mandant = Mandant.Anlegen("sg-bern", "Bern", Jetzt).Wert;

        Assert.True(mandant.EigeneDatenbankZuweisen("Mandant_SgBern").IstErfolg);
        Assert.Equal("Mandant_SgBern", mandant.Verbindungsname);

        mandant.EigeneDatenbankZuweisen(null);
        Assert.Equal(Verbindungen.System, mandant.Verbindungsname);
    }
}

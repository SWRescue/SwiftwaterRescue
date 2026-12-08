using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Aufzeichnung (AR-01, AR-02, AR-05).</summary>
public sealed class AufzeichnungTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 20, 0, 0, TimeSpan.Zero);

    private static Einsatz Neu(bool aufzeichnen) =>
        Einsatz.Starten(new EinsatzStart(Guid.NewGuid(), "Übung", "#1d7fd1", "Primaer", "Übung Aare", null, Jetzt, Guid.NewGuid(), [], [], true, null, Aufzeichnen: aufzeichnen)).Wert;

    [Fact]
    public void Start_mit_Aufzeichnen_laeuft_sofort()
    {
        var e = Neu(true);
        Assert.Equal(Aufzeichnungszustand.Laeuft, e.Aufzeichnung);
        Assert.True(e.Aufgezeichnet);
        Assert.False(Neu(false).Aufgezeichnet);
    }

    [Fact]
    public void Zustaende_start_pause_fortsetzen_stopp_und_wieder_start()
    {
        var e = Neu(false);
        Assert.True(e.AufzeichnungSteuern("start").IstErfolg);
        Assert.True(e.AufzeichnungSteuern("pause").IstErfolg);
        Assert.Equal(Aufzeichnungszustand.Pausiert, e.Aufzeichnung);
        Assert.Equal("einsatz.aufzeichnung_zustand", e.AufzeichnungSteuern("pause").Fehler!.Code);
        Assert.True(e.AufzeichnungSteuern("fortsetzen").IstErfolg);
        Assert.True(e.AufzeichnungSteuern("stopp").IstErfolg);
        Assert.Equal(Aufzeichnungszustand.Aus, e.Aufzeichnung);
        Assert.True(e.AufzeichnungSteuern("start").IstErfolg);
        Assert.Equal("einsatz.aufzeichnung_aktion", e.AufzeichnungSteuern("x").Fehler!.Code);
    }

    [Fact]
    public void Ende_beendet_Aufzeichnung_und_Loeschen_setzt_zurueck()
    {
        var e = Neu(true);
        e.Beenden(Guid.NewGuid(), Jetzt.AddHours(1));
        Assert.Equal(Aufzeichnungszustand.Aus, e.Aufzeichnung);
        Assert.Equal("einsatz.beendet", e.AufzeichnungSteuern("start").Fehler!.Code);
        Assert.True(e.Aufgezeichnet);
        e.AufzeichnungLoeschen();
        Assert.False(e.Aufgezeichnet);
    }

    [Fact]
    public void Spurpunkt_prueft_Koordinaten_und_kuerzt()
    {
        Assert.Null(Spurpunkt.Erfassen(Guid.NewGuid(), Spurart.Person, "x", null, 91, 8, Jetzt));
        var p = Spurpunkt.Erfassen(Guid.NewGuid(), Spurart.Helikopter, "4b1234", new string('H', 100), 47, 8, Jetzt)!;
        Assert.Equal(Spurpunkt.NameMaxLaenge, p.Name!.Length);
    }

    [Fact]
    public void Abschnitt_schliesst_nur_einmal()
    {
        var a = Aufzeichnungsabschnitt.Beginnen(Guid.NewGuid(), Jetzt);
        a.Schliessen(Jetzt.AddMinutes(5));
        a.Schliessen(Jetzt.AddMinutes(9));
        Assert.Equal(Jetzt.AddMinutes(5), a.Bis);
    }
}

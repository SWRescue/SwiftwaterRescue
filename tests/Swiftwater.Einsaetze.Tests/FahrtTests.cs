using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Fahrterkennung (EK-05) und «Suchgebiet erreicht» (EK-06) an der Teilnahme.</summary>
public sealed class FahrtTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    // ca. 1.1 km je 0.01° Breite
    private static Fahrtabschnitt? Melden(Teilnahme t, ref (double B, DateTimeOffset Z) alt, double breite, DateTimeOffset jetzt, bool zaehlt = true)
    {
        var f = t.FahrtVerfolgen(alt.B, 7.44, alt.Z, breite, 7.44, jetzt, zaehlt);
        alt = (breite, jetzt);
        return f;
    }

    [Fact]
    public void Fahrt_wird_nach_dem_Halt_gemeldet()
    {
        var t = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start);
        var alt = (46.95, Start);
        Assert.Null(Melden(t, ref alt, 46.96, Start.AddSeconds(60)));   // ~18 m/s: Fahrt beginnt
        Assert.NotNull(t.FahrtZuletzt);
        Assert.Null(Melden(t, ref alt, 46.97, Start.AddSeconds(120)));
        Assert.Null(Melden(t, ref alt, 46.97, Start.AddSeconds(150)));  // steht, aber noch keine 90 s
        var f = Melden(t, ref alt, 46.97, Start.AddSeconds(240));
        Assert.NotNull(f);
        Assert.True(f.Beendet);
        Assert.InRange(f.Meter, 2_000, 2_400);
        Assert.Equal(120, f.Sekunden);
        Assert.Null(t.FahrtZuletzt);
        Assert.Equal(1, t.Fahrten);
        Assert.Equal(f.Meter, t.FahrtMeter);
    }

    [Fact]
    public void Lange_Fahrt_wird_unterwegs_gemeldet_kurze_und_manuelle_nicht()
    {
        var t = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start);
        var alt = (46.95, Start);
        for (var i = 1; i <= 9; i++)
        {
            Assert.Null(Melden(t, ref alt, 46.95 + (i * 0.01), Start.AddSeconds(60 * i)));
        }

        var f = Melden(t, ref alt, 47.05, Start.AddSeconds(600));
        Assert.NotNull(f);
        Assert.False(f.Beendet);
        Assert.NotNull(t.FahrtZuletzt);

        var t2 = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start);
        var alt2 = (46.95, Start);
        Assert.Null(Melden(t2, ref alt2, 46.96, Start.AddSeconds(60), zaehlt: false));
        Assert.Null(t2.FahrtZuletzt);

        // GPS-Sprung: schnell, aber unter 500 m
        var t3 = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start);
        var alt3 = (46.95, Start);
        Assert.Null(Melden(t3, ref alt3, 46.953, Start.AddSeconds(10)));
        Assert.Null(Melden(t3, ref alt3, 46.953, Start.AddSeconds(200)));
        Assert.Null(t3.FahrtZuletzt);
    }

    [Fact]
    public void Suchgebiet_nur_einmal()
    {
        var t = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Start);
        Assert.True(t.SuchgebietErreichen(Start));
        Assert.False(t.SuchgebietErreichen(Start.AddMinutes(5)));
        Assert.Equal(Start, t.SuchgebietErreicht);
    }
}

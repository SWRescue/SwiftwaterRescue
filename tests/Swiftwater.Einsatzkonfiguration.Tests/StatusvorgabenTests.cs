using Swiftwater.Einsatzkonfiguration.Domain;

namespace Swiftwater.Einsatzkonfiguration.Tests;

public sealed class StatusvorgabenTests
{
    private static readonly Guid Typ = Guid.NewGuid();

    [Fact]
    public void Radien_werden_begrenzt_und_Systemstatus_bleiben()
    {
        var v = Statusvorgaben.Vorgabe with
        {
            Liste = [.. Statusvorgaben.Vorgabe.Liste, new Statusart(string.Empty, "Funkkontrolle", "#123456", true, true, false)],
            Typen = new Dictionary<Guid, Statustyp> { [Typ] = new(["pause"], 5, 99999, 100, 100, false) },
        };

        var ergebnis = Statusvorgaben.Pruefen(v, [Typ], ["base", "coordinator"]);

        Assert.True(ergebnis.IstErfolg);
        var t = ergebnis.Wert.Typen[Typ];
        Assert.Equal(20, t.RadiusPls);
        Assert.Equal(5000, t.RadiusPosten);
        Assert.Contains(ergebnis.Wert.Liste, s => s.Code == "travel" && s.System);
        Assert.StartsWith("c_", ergebnis.Wert.Liste.Single(s => s.Name == "Funkkontrolle").Code, StringComparison.Ordinal);
    }

    [Fact]
    public void Status_der_Automatik_lassen_sich_nicht_ausblenden()
    {
        var v = Statusvorgaben.Vorgabe with { Typen = new Dictionary<Guid, Statustyp> { [Typ] = Statustyp.Vorgabe with { Aus = ["travel", "pause"] } } };

        Assert.Equal(["pause"], Statusvorgaben.Pruefen(v, [Typ], ["base", "coordinator"]).Wert.Typen[Typ].Aus);
    }

    [Fact]
    public void Ziele_unbekannter_Einrueckoptionen_fallen_weg_unbekannter_Anfangsstatus_ist_ungueltig()
    {
        Assert.Equal(["coordinator"], Statusvorgaben.Pruefen(Statusvorgaben.Vorgabe, [Typ], ["coordinator"]).Wert.Ziele.Keys);
        var falsch = Statusvorgaben.Vorgabe with { Ziele = new Dictionary<string, Statusziel> { ["coordinator"] = new("keins", null, "keins", null, "gibtsnicht") } };
        Assert.False(Statusvorgaben.Pruefen(falsch, [Typ], ["coordinator"]).IstErfolg);
    }
}

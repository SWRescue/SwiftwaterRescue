using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Tests;

public sealed class EinsatzTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);
    private static readonly Guid Von = Guid.NewGuid();
    private static readonly Guid GruppeA = Guid.NewGuid();
    private static readonly Guid GruppeB = Guid.NewGuid();

    private static EinsatzStart Start(string? meldung = "Person in der Aare", DateTimeOffset? alarmzeit = null) =>
        new(Guid.NewGuid(), "Einsatz", "#ff4d2e", "Primaer", meldung, alarmzeit, Jetzt, Von, [GruppeA, GruppeA], [], false, null);

    [Fact]
    public void Starten_uebernimmt_Angaben_und_entfernt_doppelte_Gruppen()
    {
        var einsatz = Einsatz.Starten(Start()).Wert;

        Assert.True(einsatz.Laeuft);
        Assert.Equal(Jetzt, einsatz.Alarmzeit);
        Assert.Equal([GruppeA], einsatz.Gruppen);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Meldung_ist_Pflicht(string? meldung) =>
        Assert.Equal("einsatz.meldung_ungueltig", Einsatz.Starten(Start(meldung)).Fehler!.Code);

    [Theory]
    [InlineData(-25 * 60)]
    [InlineData(5)]
    public void Alarmzeit_hoechstens_24_Stunden_zurueck_und_nicht_in_der_Zukunft(int minuten) =>
        Assert.Equal("einsatz.alarmzeit_ungueltig", Einsatz.Starten(Start(alarmzeit: Jetzt.AddMinutes(minuten))).Fehler!.Code);

    [Fact]
    public void Nachbieten_liefert_nur_Neues()
    {
        var einsatz = Einsatz.Starten(Start()).Wert;

        var aufgebot = einsatz.Nachbieten([GruppeA, GruppeB], [], false).Wert;

        Assert.Equal([GruppeB], aufgebot.Gruppen);
        Assert.True(einsatz.IstAufgeboten(Guid.NewGuid(), [GruppeB]));
        Assert.True(einsatz.Nachbieten([GruppeA], [], false).Wert.Leer);
    }

    [Fact]
    public void Beendeter_Einsatz_laesst_sich_nicht_aendern()
    {
        var einsatz = Einsatz.Starten(Start()).Wert;
        Assert.True(einsatz.Beenden(Von, Jetzt).IstErfolg);

        Assert.False(einsatz.Laeuft);
        Assert.Equal("einsatz.beendet", einsatz.Beenden(Von, Jetzt).Fehler!.Code);
        Assert.Equal("einsatz.beendet", einsatz.Nachbieten([GruppeB], [], false).Fehler!.Code);
        Assert.Equal("einsatz.beendet", einsatz.BeitrittErlauben(true).Fehler!.Code);
    }

    [Fact]
    public void Alle_aufbieten_macht_niemanden_ausdruecklich_aufgeboten()
    {
        var einsatz = Einsatz.Starten(Start() with { Gruppen = [], Alle = true }).Wert;

        Assert.True(einsatz.AlleAufgeboten);
        Assert.False(einsatz.IstAufgeboten(Guid.NewGuid(), [GruppeA]));
    }
}

public sealed class TeilnahmeTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Austreten_entfernt_Spezialrolle_und_Wiedereintritt_setzt_zurueck()
    {
        var teilnahme = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Jetzt);
        teilnahme.RolleSetzen(Guid.NewGuid());

        teilnahme.Austreten(Jetzt.AddMinutes(5), entfernt: true);
        Assert.False(teilnahme.Aktiv);
        Assert.True(teilnahme.Entfernt);
        Assert.Null(teilnahme.SpezialrolleId);

        var option = Guid.NewGuid();
        teilnahme.Wiedereintreten(option, Jetzt.AddMinutes(10));
        Assert.True(teilnahme.Aktiv);
        Assert.False(teilnahme.Entfernt);
        Assert.Equal(option, teilnahme.EinrueckoptionId);
        Assert.Equal(Jetzt.AddMinutes(10), teilnahme.Angenommen);
    }

    [Theory]
    [InlineData(91.0, 7.0)]
    [InlineData(46.0, 181.0)]
    [InlineData(46.0, null)]
    public void Ungueltiger_Standort_wird_abgelehnt(double? breite, double? laenge)
    {
        var teilnahme = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Jetzt);

        Assert.Equal("einsatz.standort_ungueltig", teilnahme.StandortSetzen(breite, laenge, 10, false, Jetzt).Fehler!.Code);
    }

    [Fact]
    public void Standort_loeschen_setzt_alles_zurueck()
    {
        var teilnahme = Teilnahme.Annehmen(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Jetzt);
        Assert.True(teilnahme.StandortSetzen(46.95, 7.44, 8, true, Jetzt).IstErfolg);
        Assert.True(teilnahme.StandortManuell);

        Assert.True(teilnahme.StandortSetzen(null, null, null, false, Jetzt).IstErfolg);
        Assert.Null(teilnahme.StandortZeit);
        Assert.False(teilnahme.StandortManuell);
    }
}

public sealed class InhalteTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Nachricht_braucht_Text()
    {
        Assert.Equal("nachricht.text_ungueltig", Nachricht.Senden(Guid.NewGuid(), Guid.NewGuid(), " ", [], null, null, Jetzt).Fehler!.Code);
        Assert.Equal("Hallo", Nachricht.Senden(Guid.NewGuid(), Guid.NewGuid(), " Hallo ", [], null, null, Jetzt).Wert.Text);
    }

    [Fact]
    public void Lesestand_geht_nur_vorwaerts()
    {
        var stand = Lesestand.Anlegen(Guid.NewGuid(), Guid.NewGuid());
        stand.Setzen(Jetzt);
        stand.Setzen(Jetzt.AddMinutes(-5));

        Assert.Equal(Jetzt, stand.GelesenBis);
    }

    [Fact]
    public void Rettling_wechselt_Stand()
    {
        var rettling = Rettling.Erfassen(Guid.NewGuid(), 1, "Person 1", null).Wert;
        Assert.Equal("Vermisst", rettling.Stand);

        Assert.True(rettling.FundortSetzen(46.9, 7.4).IstErfolg);
        Assert.Equal("StandortBekannt", rettling.Stand);

        rettling.GerettetSetzen(true, Jetzt);
        rettling.GerettetSetzen(true, Jetzt.AddMinutes(3));
        Assert.Equal("Gerettet", rettling.Stand);
        Assert.Equal(Jetzt, rettling.Gerettet);
    }

    [Fact]
    public void Externe_pruefen_Farbe_und_Name()
    {
        var angaben = new ExterneAngaben("Polizei", null, null, "POL", "#ABCDEF", null, null);
        Assert.Equal("#abcdef", Externe.Erfassen(Guid.NewGuid(), angaben).Wert.Farbe);
        Assert.Equal("externe.farbe_ungueltig", Externe.Erfassen(Guid.NewGuid(), angaben with { Farbe = "rot" }).Fehler!.Code);
        Assert.Equal("externe.name_ungueltig", Externe.Erfassen(Guid.NewGuid(), angaben with { Name = "" }).Fehler!.Code);
    }

    [Fact]
    public void Push_Geraet_verlangt_bekannte_Plattform()
    {
        Assert.Equal("push.plattform_ungueltig", PushGeraet.Anmelden(Guid.NewGuid(), null, "abc", "Windows", Jetzt).Fehler!.Code);
        Assert.Equal("push.token_ungueltig", PushGeraet.Anmelden(Guid.NewGuid(), null, "", "Web", Jetzt).Fehler!.Code);
        Assert.True(PushGeraet.Anmelden(Guid.NewGuid(), null, "abc", "Android", Jetzt).IstErfolg);
    }
}

using Swiftwater.Identitaet.Domain.Konten;
using Swiftwater.Identitaet.Domain.Sitzungen;

namespace Swiftwater.Identitaet.Tests;

public sealed class KontoUndSitzungTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("a")]
    [InlineData("")]
    [InlineData("mit\tsteuerzeichen")]
    public void Ungueltiger_Anmeldename_wird_abgelehnt(string name)
    {
        Assert.Equal("konto.anmeldename_ungueltig", Konto.Anlegen(name, "Name", null, Jetzt).Fehler?.Code);
    }

    [Fact]
    public void Anmeldename_und_Email_werden_normalisiert()
    {
        var konto = Konto.Anlegen(" Anna.Muster ", "Anna", "Anna@Example.CH", Jetzt).Wert;

        Assert.Equal("ANNA.MUSTER", konto.NormalisierterAnmeldename);
        Assert.Equal("ANNA@EXAMPLE.CH", konto.NormalisierteEmail);
    }

    [Fact]
    public void Fuenf_Fehlversuche_sperren_fuer_15_Minuten()
    {
        var konto = Konto.Anlegen("anna", "Anna", null, Jetzt).Wert;

        for (var i = 0; i < Konto.MaxFehlversuche; i++)
        {
            konto.FehlversuchZaehlen(Jetzt.AddMinutes(i));
        }

        Assert.True(konto.IstGesperrt(Jetzt.AddMinutes(10)));
        Assert.False(konto.IstGesperrt(Jetzt.AddMinutes(16)));
    }

    [Fact]
    public void Fehlversuche_ausserhalb_des_Fensters_zaehlen_neu()
    {
        var konto = Konto.Anlegen("anna", "Anna", null, Jetzt).Wert;

        for (var i = 0; i < Konto.MaxFehlversuche - 1; i++)
        {
            konto.FehlversuchZaehlen(Jetzt);
        }

        konto.FehlversuchZaehlen(Jetzt.AddMinutes(20));

        Assert.False(konto.IstGesperrt(Jetzt.AddMinutes(20)));
        Assert.Equal(1, konto.Fehlversuche);
    }

    [Fact]
    public void TOTP_Schritt_gilt_nur_einmal()
    {
        var konto = Konto.Anlegen("anna", "Anna", null, Jetzt).Wert;

        Assert.True(konto.TotpSchrittVerwenden(100));
        Assert.False(konto.TotpSchrittVerwenden(100));
        Assert.False(konto.TotpSchrittVerwenden(99));
        Assert.True(konto.TotpSchrittVerwenden(101));
    }

    [Fact]
    public void Browser_Sitzung_verfaellt_nach_90_Tagen_ohne_Verwendung()
    {
        var sitzung = Sitzung.Beginnen(KontoId.Neu(), Geraeteart.Browser, null, null, new byte[32], Jetzt);

        Assert.True(sitzung.IstGueltig(Jetzt.AddDays(89)));
        Assert.False(sitzung.IstGueltig(Jetzt.AddDays(90)));
    }

    [Fact]
    public void App_mit_Push_bleibt_angemeldet()
    {
        var sitzung = Sitzung.Beginnen(KontoId.Neu(), Geraeteart.App, "Handy", "1.0", new byte[32], Jetzt);
        sitzung.PushKennungSetzen("push-123");

        Assert.True(sitzung.IstGueltig(Jetzt.AddYears(2)));
    }

    [Fact]
    public void Erneuern_merkt_den_vorherigen_Token_fuer_die_Gnadenfrist()
    {
        var alt = new byte[32];
        var neu = Enumerable.Repeat((byte)1, 32).ToArray();
        var sitzung = Sitzung.Beginnen(KontoId.Neu(), Geraeteart.Browser, null, null, alt, Jetzt);

        sitzung.Erneuern(neu, Jetzt.AddMinutes(10));

        Assert.Equal(alt, sitzung.VorherigerTokenHash);
        Assert.True(sitzung.InGnadenfrist(Jetzt.AddMinutes(10).AddSeconds(30)));
        Assert.False(sitzung.InGnadenfrist(Jetzt.AddMinutes(12)));
    }
}

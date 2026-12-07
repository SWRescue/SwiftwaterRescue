using Swiftwater.Einsatzkonfiguration.Domain;

namespace Swiftwater.Einsatzkonfiguration.Tests;

public sealed class EinsatztypTests
{
    private static readonly EinsatztypDaten Basis = new(
        "Einsatz", "#FF4D2E", Kategorie.Primaer, Alarmstufe.Kritisch, null, null, true, false, false, false, false, false, Bezug.Pflicht, null, [], [], [], [], true);

    [Fact]
    public void Primaereinsatz_hat_keinen_Bezug_und_Farbe_wird_klein_geschrieben()
    {
        var typ = Einsatztyp.Anlegen(Basis, 1).Wert;

        Assert.Equal(Bezug.Kein, typ.Bezug);
        Assert.Equal("#ff4d2e", typ.Farbe);
        Assert.True(typ.UebungsmodusKritisch);
    }

    [Fact]
    public void Sekundaereinsatz_alarmiert_nie()
    {
        var typ = Einsatztyp.Anlegen(Basis with { Kategorie = Kategorie.Sekundaer, Bezug = Bezug.Optional }, 1).Wert;

        Assert.Equal(Alarmstufe.Keine, typ.Alarmstufe);
        Assert.False(typ.UebungsmodusKritisch);
        Assert.Equal(Bezug.Optional, typ.Bezug);
        Assert.Equal(Alarmstufe.Leise, typ.WirksameStufeNachrichten);
    }

    [Theory]
    [InlineData(Alarmstufe.Kritisch, Alarmstufe.Normal)]
    [InlineData(Alarmstufe.Hoch, Alarmstufe.Normal)]
    [InlineData(Alarmstufe.Leise, Alarmstufe.Leise)]
    [InlineData(Alarmstufe.Keine, Alarmstufe.Leise)]
    public void Stufen_ohne_Einstellung_folgen_der_Alarmstufe(Alarmstufe alarm, Alarmstufe erwartet)
    {
        var typ = Einsatztyp.Anlegen(Basis with { Alarmstufe = alarm }, 1).Wert;

        Assert.Equal(erwartet, typ.WirksameStufeNachrichten);
        Assert.Equal(erwartet, typ.WirksameStufeEnde);
    }

    [Fact]
    public void Vorauswahl_enthaelt_keine_ausgeschlossenen_Gruppen()
    {
        var aus = Guid.NewGuid();
        var an = Guid.NewGuid();

        var typ = Einsatztyp.Anlegen(Basis with { GruppenAus = [aus], GruppenVorauswahl = [aus, an, an] }, 1).Wert;

        Assert.Equal([an], typ.GruppenVorauswahl);
    }

    [Theory]
    [InlineData("", "#ff0000", null, "einsatztyp.name_ungueltig")]
    [InlineData("Typ", "rot", null, "einsatztyp.farbe_ungueltig")]
    [InlineData("Typ", "#ff0000", "trompete", "einsatztyp.ton_ungueltig")]
    public void Ungueltige_Angaben_werden_abgelehnt(string name, string farbe, string? ton, string code)
    {
        var ergebnis = Einsatztyp.Anlegen(Basis with { Name = name, Farbe = farbe, Ton = ton }, 1);

        Assert.Equal(code, ergebnis.Fehler!.Code);
    }

    [Fact]
    public void Unbekannte_Funktion_wird_abgelehnt_bekannte_ausgeschaltet()
    {
        Assert.Equal("einsatztyp.funktion_unbekannt", Einsatztyp.Anlegen(Basis with { FunktionenAus = ["fliegen"] }, 1).Fehler!.Code);

        var typ = Einsatztyp.Anlegen(Basis with { FunktionenAus = ["voice", "voice"] }, 1).Wert;
        Assert.False(typ.FunktionAn("voice"));
        Assert.True(typ.FunktionAn("msg"));
        Assert.Single(typ.FunktionenAus);
    }

    [Fact]
    public void Loeschen_deaktiviert_und_markiert()
    {
        var typ = Einsatztyp.Anlegen(Basis, 1).Wert;

        typ.Loeschen();

        Assert.True(typ.Geloescht);
        Assert.False(typ.Aktiv);
    }

    [Fact]
    public void Startwerte_wie_in_der_PHP_Version()
    {
        Assert.Equal(["Einsatz", "Übung"], Startwerte.Einsatztypen().Select(t => t.Name));
        Assert.All(Enum.GetValues<Kategorie>(), k => Assert.Contains(Startwerte.Einrueckoptionen(), o => o.Kategorie == k && o.Aktiv));
        Assert.Equal(10, Startwerte.Spezialrollen().Count);
        Assert.Single(Startwerte.Spezialrollen(), r => r.Kategorie == Kategorie.Primaer && r.Leitung);
    }

    [Fact]
    public void Vorlage_externe_verlangt_ganzen_Standort()
    {
        Assert.Equal("vorlage.standort_ungueltig", VorlageExterne.Anlegen("Seepolizei", null, null, "SP", "#123456", 47.1, null, true).Fehler!.Code);
        Assert.Equal("vorlage.kuerzel_zu_lang", VorlageExterne.Anlegen("Seepolizei", null, null, "SEEPO", null, null, null, true).Fehler!.Code);
        Assert.True(VorlageExterne.Anlegen("Seepolizei", " ", null, "SP", null, 47.1, 8.5, true).IstErfolg);
    }
}

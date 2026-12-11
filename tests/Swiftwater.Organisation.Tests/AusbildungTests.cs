using Swiftwater.Organisation.Domain;
using Swiftwater.Organisation.Domain.Ausbildung;

namespace Swiftwater.Organisation.Tests;

public sealed class AusbildungTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Heute = new(2026, 12, 7);
    private static readonly Guid Person = Guid.NewGuid();

    private static Faehigkeit Faehigkeit(GueltigkeitArt art = GueltigkeitArt.Unbegrenzt, int wert = 0, int vorwarnung = 30, PflichtArt pflicht = PflichtArt.Nein, Guid[]? gilt = null, Guid[]? pflichtGruppen = null) =>
        Domain.Ausbildung.Faehigkeit.Anlegen(new FaehigkeitDaten("Rettungsschwimmen", "Wasser", null, 0, art, wert, vorwarnung, gilt, pflicht, pflichtGruppen, false)).Wert;

    private static Ausbildungseintrag Eintrag(Faehigkeit f, DateOnly datum) =>
        Ausbildungseintrag.Erfassen(Person, f, datum, null, Person, Jetzt).Wert;

    [Fact]
    public void Ablauf_nach_Monaten_und_auf_Jahresende()
    {
        Assert.Equal(new DateOnly(2027, 3, 14), Faehigkeit(GueltigkeitArt.Monate, 12).Ablauf(new DateOnly(2026, 3, 15)));
        Assert.Equal(new DateOnly(2028, 12, 31), Faehigkeit(GueltigkeitArt.Jahresende, 2).Ablauf(new DateOnly(2026, 3, 15)));
        Assert.Null(Faehigkeit().Ablauf(new DateOnly(2026, 3, 15)));
    }

    [Fact]
    public void Stand_gueltig_bald_ablaufend_und_abgelaufen()
    {
        var f = Faehigkeit(GueltigkeitArt.Monate, 12, vorwarnung: 30);

        Assert.Equal(StandArt.Gueltig, AusbildungStand.Berechnen(f, false, [Eintrag(f, new DateOnly(2026, 6, 1))], Heute).Art);
        Assert.Equal(StandArt.LaeuftBaldAb, AusbildungStand.Berechnen(f, false, [Eintrag(f, new DateOnly(2025, 12, 20))], Heute).Art);
        Assert.Equal(StandArt.Abgelaufen, AusbildungStand.Berechnen(f, false, [Eintrag(f, new DateOnly(2025, 12, 1))], Heute).Art);
    }

    [Fact]
    public void Neuster_Eintrag_zaehlt()
    {
        var f = Faehigkeit(GueltigkeitArt.Monate, 12);
        var stand = AusbildungStand.Berechnen(f, false, [Eintrag(f, new DateOnly(2024, 1, 1)), Eintrag(f, new DateOnly(2026, 11, 1))], Heute);

        Assert.Equal(StandArt.Gueltig, stand.Art);
        Assert.Equal(new DateOnly(2026, 11, 1), stand.Datum);
    }

    [Fact]
    public void Pflicht_ohne_Eintrag_fehlt_sonst_nicht_erfasst()
    {
        var f = Faehigkeit();

        Assert.Equal(StandArt.Fehlt, AusbildungStand.Berechnen(f, true, [], Heute).Art);
        Assert.Equal(StandArt.NichtErfasst, AusbildungStand.Berechnen(f, false, [], Heute).Art);
    }

    [Fact]
    public void Pflicht_nach_Gruppen()
    {
        var boot = Guid.NewGuid();
        var f = Faehigkeit(pflicht: PflichtArt.Gruppen, pflichtGruppen: [boot]);

        Assert.True(f.IstPflicht([boot]));
        Assert.False(f.IstPflicht([Guid.NewGuid()]));
    }

    [Fact]
    public void Faehigkeit_nur_fuer_bestimmte_Gruppen()
    {
        var boot = Guid.NewGuid();
        var f = Faehigkeit(pflicht: PflichtArt.Alle, gilt: [boot]);

        Assert.True(f.GiltFuer([boot]));
        Assert.False(f.GiltFuer([]));
        Assert.False(f.IstPflicht([]));
    }

    [Fact]
    public void Ausbildung_in_der_Zukunft_wird_abgelehnt()
    {
        Assert.Equal("ausbildung.datum_zukunft", Ausbildungseintrag.Erfassen(Person, Faehigkeit(), Heute.AddDays(5), null, Person, Jetzt).Fehler?.Code);
    }

    [Fact]
    public void Deaktivierte_Faehigkeit_nimmt_keine_Ausbildung_an()
    {
        var f = Faehigkeit();
        f.Deaktivieren();

        Assert.False(Ausbildungseintrag.Erfassen(Person, f, Heute, null, Person, Jetzt).IstErfolg);
    }

    [Fact]
    public void Naechste_freie_Farbe_aus_der_Palette()
    {
        var erste = Farbe.Palette[0];

        Assert.Equal(Farbe.Palette[1], Farbe.NaechsteFreie([erste]));
        Assert.True(Farbe.IstGueltig("#1a2B3c"));
        Assert.False(Farbe.IstGueltig("red"));
    }
}

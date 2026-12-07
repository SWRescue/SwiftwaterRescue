using System.Globalization;
using Swiftwater.Organisation.Domain.Verfuegbarkeit;
using Swiftwater.SharedKernel;

namespace Swiftwater.Organisation.Tests;

public sealed class EinsatzfaehigkeitTests
{
    private static readonly MandantId Hier = new(Guid.NewGuid());
    private static readonly MandantId Dort = new(Guid.NewGuid());
    private static readonly Guid Person = Guid.NewGuid();

    // Montag, 7. Dezember 2026, 12:00 Ortszeit (UTC+1)
    private static readonly DateTimeOffset Mittag = new(2026, 12, 7, 11, 0, 0, TimeSpan.Zero);

    private static Abwesenheit Abwesend(DateTimeOffset von, DateTimeOffset? bis, AbwesenheitArt art = AbwesenheitArt.Abwesend, params Guid[] mandanten) =>
        Abwesenheit.Erfassen(Person, Person, art, von, bis, null, mandanten, Mittag).Wert;

    private static Einsatzzeitregel Regel(RegelArt art, Wochentage tage, string? von = null, string? bis = null, params Guid[] mandanten) =>
        Einsatzzeitregel.Erfassen(Person, art, tage, von is null ? null : TimeOnly.Parse(von, CultureInfo.InvariantCulture), bis is null ? null : TimeOnly.Parse(bis, CultureInfo.InvariantCulture), null, mandanten).Wert;

    [Fact]
    public void Ohne_Angaben_einsatzfaehig()
    {
        Assert.Null(Einsatzfaehigkeit.Pruefen(Hier, Mittag, [], []));
        Assert.Null(Einsatzfaehigkeit.Bis(Hier, Mittag, [], []));
    }

    [Fact]
    public void Abwesenheit_gilt_bis_zu_ihrem_Ende()
    {
        var ende = Mittag.AddDays(2);
        var abw = new[] { Abwesend(Mittag.AddHours(-1), ende) };

        Assert.Equal(NichtEinsatzfaehigGrund.Abwesend, Einsatzfaehigkeit.Pruefen(Hier, Mittag, abw, []));
        Assert.Equal(ende, Einsatzfaehigkeit.Bis(Hier, Mittag, abw, []));
        Assert.Null(Einsatzfaehigkeit.Pruefen(Hier, ende, abw, []));
    }

    [Fact]
    public void Ausgesetzt_wird_als_eigener_Grund_gemeldet()
    {
        var abw = new[] { Abwesend(Mittag.AddHours(-1), null, AbwesenheitArt.Ausgesetzt) };

        Assert.Equal(NichtEinsatzfaehigGrund.Ausgesetzt, Einsatzfaehigkeit.Pruefen(Hier, Mittag, abw, []));
        Assert.Null(Einsatzfaehigkeit.Bis(Hier, Mittag, abw, []));
    }

    [Fact]
    public void Abwesenheit_nur_in_einer_anderen_Organisation_zaehlt_hier_nicht()
    {
        var abw = new[] { Abwesend(Mittag.AddHours(-1), null, AbwesenheitArt.Abwesend, Dort.Wert) };

        Assert.Null(Einsatzfaehigkeit.Pruefen(Hier, Mittag, abw, []));
        Assert.Equal(NichtEinsatzfaehigGrund.Abwesend, Einsatzfaehigkeit.Pruefen(Dort, Mittag, abw, []));
    }

    [Fact]
    public void Ausserhalb_der_Einsatzzeit_nicht_einsatzfaehig_bis_zum_Beginn()
    {
        // Werktags 18–22 Uhr
        var regeln = new[] { Regel(RegelArt.Einsatzzeit, Wochentage.Montag | Wochentage.Dienstag, "18:00", "22:00") };

        Assert.Equal(NichtEinsatzfaehigGrund.AusserhalbEinsatzzeit, Einsatzfaehigkeit.Pruefen(Hier, Mittag, [], regeln));
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 17, 0, 0, TimeSpan.Zero), Einsatzfaehigkeit.Bis(Hier, Mittag, [], regeln));
        Assert.Null(Einsatzfaehigkeit.Pruefen(Hier, Mittag.AddHours(7), [], regeln));
    }

    [Fact]
    public void Ausgesetzt_ueber_Mitternacht_greift_am_Folgetag()
    {
        // Montag 22:00 bis Dienstag 06:00
        var regel = Regel(RegelArt.Ausgesetzt, Wochentage.Montag, "22:00", "06:00");

        Assert.True(regel.Greift(new DateTime(2026, 12, 7, 23, 0, 0)));
        Assert.True(regel.Greift(new DateTime(2026, 12, 8, 5, 59, 0)));
        Assert.False(regel.Greift(new DateTime(2026, 12, 8, 6, 0, 0)));
        Assert.False(regel.Greift(new DateTime(2026, 12, 7, 21, 0, 0)));
        Assert.False(regel.Greift(new DateTime(2026, 12, 8, 23, 0, 0)));
    }

    [Fact]
    public void Ganztaegige_Regel_greift_am_ganzen_Wochentag()
    {
        var regel = Regel(RegelArt.Ausgesetzt, Wochentage.Montag);

        Assert.True(regel.GanzerTag);
        Assert.Equal(NichtEinsatzfaehigGrund.RegelAusgesetzt, Einsatzfaehigkeit.Pruefen(Hier, Mittag, [], [regel]));
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 23, 0, 0, TimeSpan.Zero), Einsatzfaehigkeit.Bis(Hier, Mittag, [], [regel]));
    }

    [Fact]
    public void Regel_ohne_Wochentag_wird_abgelehnt()
    {
        Assert.False(Einsatzzeitregel.Erfassen(Person, RegelArt.Einsatzzeit, 0, null, null, null, []).IstErfolg);
    }

    [Fact]
    public void Abwesenheit_mit_Ende_vor_Beginn_wird_abgelehnt()
    {
        Assert.False(Abwesenheit.Erfassen(Person, Person, AbwesenheitArt.Abwesend, Mittag, Mittag.AddHours(-1), null, [], Mittag).IstErfolg);
    }

    [Fact]
    public void Beenden_setzt_das_Ende_auf_jetzt()
    {
        var abwesenheit = Abwesend(Mittag.AddDays(-1), null);

        abwesenheit.Beenden(Mittag);

        Assert.Equal(Mittag, abwesenheit.Bis);
        Assert.False(abwesenheit.IstAktiv(Mittag));
    }
}

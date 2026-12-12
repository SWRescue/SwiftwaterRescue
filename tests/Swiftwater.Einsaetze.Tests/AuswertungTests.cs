using Swiftwater.Einsaetze.Application;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsaetze.Domain;

namespace Swiftwater.Einsaetze.Tests;

/// <summary>Statistik, Einsatzzeit, Einsicht und anonyme Ansicht (LO-02, LO-04 bis LO-06, LO-12).</summary>
public sealed class AuswertungTests
{
    private static readonly DateTimeOffset Alarm = new(2026, 11, 30, 22, 0, 0, TimeSpan.Zero);
    private static readonly Guid Typ = Guid.NewGuid();
    private static readonly Guid Option = Guid.NewGuid();

    private static Einsatz Neu(DateTimeOffset alarm, bool uebung = false, Guid? typ = null)
    {
        var e = Einsatz.Starten(new EinsatzStart(typ ?? Typ, "Einsatz", "#1d7fd1", "Primaer", "Aare", alarm, alarm, Guid.NewGuid(), [], [], true, null, PlanungId: uebung ? Guid.NewGuid() : null)).Wert;
        e.Beenden(Guid.NewGuid(), alarm.AddHours(2));
        return e;
    }

    [Fact]
    public void Einsatzzeit_summiert_Abschnitte_und_Reaktion_bleibt_bei_der_ersten_Annahme()
    {
        var e = Neu(Alarm);
        var t = Teilnahme.Annehmen(e.Id, Guid.NewGuid(), Option, Alarm.AddMinutes(5));
        t.Austreten(Alarm.AddMinutes(35), entfernt: false);
        t.Wiedereintreten(Option, Alarm.AddMinutes(60));
        Assert.Equal(TimeSpan.FromMinutes(40), t.Einsatzzeit(Alarm.AddMinutes(70)));
        t.Austreten(Alarm.AddMinutes(90), entfernt: false);
        Assert.Equal(TimeSpan.FromMinutes(60), t.Einsatzzeit(Alarm.AddHours(5)));
        Assert.Equal(300, Statistik.Reaktion(e, t));
        Assert.Null(Statistik.Reaktion(Neu(Alarm, uebung: true), t));
    }

    [Fact]
    public void Weg_laesst_Spruenge_weg()
    {
        var e = Guid.NewGuid();
        var k = Guid.NewGuid();
        var punkte = new[]
        {
            Spurpunkt.Erfassen(e, Spurart.Person, k.ToString(), null, 46.0, 7.0, Alarm)!,
            Spurpunkt.Erfassen(e, Spurart.Person, k.ToString(), null, 46.001, 7.0, Alarm.AddSeconds(60))!,
            Spurpunkt.Erfassen(e, Spurart.Person, k.ToString(), null, 47.0, 7.0, Alarm.AddSeconds(61))!,
            Spurpunkt.Erfassen(e, Spurart.Rettling, Guid.NewGuid().ToString(), null, 46.5, 7.0, Alarm)!,
        };
        var wege = Statistik.Wege(punkte);
        Assert.Equal(111, wege[(e, k)]);
        Assert.Single(wege);
    }

    [Fact]
    public void Kennzahlen_je_Typ_getrennt_und_Filter_nach_Art()
    {
        var einsatz = Neu(Alarm);
        var uebung = Neu(Alarm.AddDays(-40), uebung: true);
        var anderer = Neu(Alarm.AddDays(-1), typ: Guid.NewGuid());
        var a = Teilnahme.Annehmen(einsatz.Id, Guid.NewGuid(), Option, Alarm.AddMinutes(2));
        var b = Teilnahme.Annehmen(einsatz.Id, Guid.NewGuid(), Option, Alarm.AddMinutes(4));
        var c = Teilnahme.Annehmen(uebung.Id, a.KontoId, Option, uebung.Alarmzeit.AddMinutes(1));

        var dto = Statistik.Einsaetze([einsatz, uebung, anderer], [a, b, c], new Dictionary<Guid, int> { [einsatz.Id] = 1 });
        var typ = dto.Typen.Single(t => t.EinsatztypId == Typ);
        Assert.Equal(2, typ.Anzahl);
        Assert.Equal(1, typ.Uebungen);
        Assert.Equal(180, typ.ReaktionMittel);
        Assert.Equal(1, typ.Rettlinge);
        Assert.Equal(1.5, typ.TeilnehmendeMittel);
        Assert.Equal(2, dto.Typen.Count);
        Assert.Equal(einsatz.Id, dto.Einsaetze[0].Id);

        Assert.True(new StatistikFilter(null, null, null, "uebung", null).Passt(uebung));
        Assert.False(new StatistikFilter(null, null, null, "einsatz", null).Passt(uebung));
        Assert.False(new StatistikFilter(null, null, [Typ], null, null).Passt(anderer));
        Assert.Equal("statistik.art_ungueltig", new StatistikFilter(null, null, null, "x", null).Pruefen().Fehler!.Code);
        Assert.Equal("statistik.zeitraum_ungueltig", new StatistikFilter(Alarm, Alarm.AddDays(-1), null, null, null).Pruefen().Fehler!.Code);
    }

    [Fact]
    public void Personen_mit_Monaten_lueckenlos_in_Schweizer_Zeit()
    {
        // 30.11. 23:30 UTC ist in der Schweiz bereits Dezember
        var alarm = new DateTimeOffset(2026, 11, 30, 23, 30, 0, TimeSpan.Zero);
        var einsatz = Neu(alarm);
        var uebung = Neu(new DateTimeOffset(2026, 9, 10, 8, 0, 0, TimeSpan.Zero), uebung: true);
        var konto = Guid.NewGuid();
        var t1 = Teilnahme.Annehmen(einsatz.Id, konto, Option, alarm.AddMinutes(10));
        t1.StatusSetzen("travel", alarm.AddMinutes(10));
        t1.StatusSetzen("site", alarm.AddMinutes(25));
        t1.StatusSetzen("water", alarm.AddMinutes(40));
        t1.StatusSetzen("base", alarm.AddMinutes(50));
        t1.StatusSetzen("site", alarm.AddMinutes(60));
        t1.Austreten(alarm.AddMinutes(70), entfernt: false);
        var t2 = Teilnahme.Annehmen(uebung.Id, konto, Option, uebung.Alarmzeit);

        var dto = Statistik.Personen([einsatz, uebung], [t1, t2], new Dictionary<(Guid, Guid), double> { [(einsatz.Id, konto)] = 500 }, new Dictionary<(Guid, Guid), double> { [(einsatz.Id, konto)] = 420 }, _ => "Anna", _ => "Boot", alarm.AddDays(1));
        var p = Assert.Single(dto.Personen);
        Assert.Equal(1, p.Einsaetze);
        Assert.Equal(1, p.Uebungen);
        Assert.Equal(600, p.ReaktionMittel);
        Assert.Equal(500, p.Meter);
        Assert.Equal(3600 + 7200, p.Sekunden);

        // ST-11: Eintreffen nach 15 min; vor Ort 25..50 und 60..70 = 35 min (Austritt schliesst ab); WZT-08
        Assert.Equal(900, p.EintreffMittel);
        Assert.Equal(35 * 60, p.VorOrtSekunden);
        Assert.Equal(420, p.Wassersekunden);
        Assert.Equal(new AnzahlDto("Boot", 2), Assert.Single(p.Einrueckoptionen));
        Assert.Equal(["2026-09", "2026-10", "2026-11", "2026-12"], dto.Monate.Select(m => m.Monat));
        Assert.Equal(1, dto.Monate[^1].Einsaetze);
        Assert.Equal(1, dto.Monate[0].Uebungen);
    }

    [Fact]
    public void Einsicht_standard_anonym_mit_allen_Knoepfen_und_pruefen()
    {
        var e = Einsichtseinstellung.Standard();
        Assert.Equal(Einsichtsart.Anonym, e.Art);
        Assert.True(e.Zeigt(Einsichtsknopf.Replay));
        Assert.True(e.Setzen(Einsichtsart.Vollstaendig, [Einsichtsknopf.Replay, Einsichtsknopf.Log, Einsichtsknopf.Log]).IstErfolg);
        Assert.Equal([Einsichtsknopf.Log, Einsichtsknopf.Replay], e.Knoepfe);
        Assert.False(e.Zeigt(Einsichtsknopf.ReviewPdf));
        Assert.True(e.Setzen(Einsichtsart.Aus, Einsichtsknopf.Alle).IstErfolg);
        Assert.False(e.Zeigt(Einsichtsknopf.Log));
        Assert.Equal("einsicht.art_ungueltig", e.Setzen("x", []).Fehler!.Code);
        Assert.Equal("einsicht.knopf_ungueltig", e.Setzen(Einsichtsart.Anonym, ["x"]).Fehler!.Code);
    }

    [Fact]
    public void Pseudonyme_ersetzen_Namen_ausser_dem_eigenen_und_zaehlen_alle_Teilnehmenden()
    {
        var ich = Guid.NewGuid();
        var anna = Guid.NewGuid();
        var bea = Guid.NewGuid();
        var namen = new Dictionary<Guid, string> { [ich] = "Ich Selbst", [anna] = "Anna Muster", [bea] = "Bea" };
        var p = new Pseudonyme(ich, [bea, ich, anna], namen, [(1, "Hans Fluss")]);

        Assert.Equal("Einsatzkraft 1", p.Person(bea));
        Assert.Equal("Einsatzkraft 3", p.Person(anna));
        Assert.Equal(Guid.Empty, p.Konto(anna));
        Assert.Equal(ich, p.Konto(ich));
        Assert.Equal("Einsatzkraft 3 sieht Rettling 1, Ich Selbst hilft", p.Text("Anna Muster sieht Hans Fluss, Ich Selbst hilft"));

        var log = p.Log(new EinsatzlogDto(1, Alarm, anna, "Anna Muster", "entfernt", new Dictionary<string, string> { ["person"] = "Bea" }));
        Assert.Equal("Einsatzkraft 3", log.Person);
        Assert.Equal(Guid.Empty, log.KontoId);
        Assert.Equal("Einsatzkraft 1", log.Daten["person"]);
        var eigen = p.Log(new EinsatzlogDto(2, Alarm, ich, "Ich Selbst", "annahme", new Dictionary<string, string>()));
        Assert.Equal("Ich Selbst", eigen.Person);
    }
}

using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;
using Swiftwater.Umwelt.Infrastructure.Quellen;

namespace Swiftwater.Umwelt.Tests;

/// <summary>Kennlinie, Vorhersage und Meldungen der Fliessgeschwindigkeit (PA-09, PA-10, PA-12).</summary>
public sealed class FliessgeschwindigkeitTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly Driftfaktoren Faktoren = new(0.8, 1.0, 20);

    private static readonly Meldeschwellen Schwellen = new(Faktoren, 20, 1.0, 2, 25, true, true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Rechteckiges Gerinne von 20 m Breite mit steilen Ufern, Sohle auf 500 m ü. M.</summary>
    private static readonly double[][] Rechteck = [[0, 505], [1, 500], [21, 500], [22, 505]];

    [Fact]
    public void Flaeche_im_Rechteck_und_bei_teilweise_benetztem_Ufer()
    {
        // 20 m × 2 m plus zwei Uferdreiecke (je 0.4 m × 2 m / 2)
        Assert.Equal(40.8, Fliessrechnung.Flaeche(Rechteck, 502), 6);
        Assert.Equal(0, Fliessrechnung.Flaeche(Rechteck, 499));

        // Lücken über 50 m gelten als ausserhalb des Gerinnes
        Assert.Equal(0, Fliessrechnung.Flaeche([[0, 500], [60, 500]], 502));
    }

    [Fact]
    public void Anpassung_findet_Potenzgesetz_und_braucht_genug_Paare()
    {
        var paare = Enumerable.Range(1, 30).Select(i => (Q: i * 5.0, V: 0.5 * Math.Pow(i * 5.0, 0.4))).ToList();
        var (a, m, r2) = Fliessrechnung.Anpassen(paare)!.Value;
        Assert.Equal(0.5, a, 6);
        Assert.Equal(0.4, m, 6);
        Assert.Equal(1, r2, 6);

        Assert.Null(Fliessrechnung.Anpassen(paare.Take(Fliessrechnung.MindestPaare - 1).ToList()));
    }

    [Fact]
    public void Kennlinie_aus_Querprofil_und_Messreihe()
    {
        var (abfluss, pegel) = Reihe(v => 0.5 * Math.Pow(v, 0.4));
        var profil = new Querprofil(10_050, 50, "2024-04-01", "Bern", Rechteck);
        var d = Fliessrechnung.Berechnen(new Kennlinienrohdaten("CH0000370000", 10_000, abfluss, pegel, [profil], []));

        Assert.Equal(Kennliniendaten.Profil, d.Quelle);
        Assert.Equal(0.5, d.A!.Value, 2);
        Assert.Equal(0.4, d.M!.Value, 2);
        Assert.True(d.R2 > 0.99);
        Assert.Equal(300, d.Anzahl);
        Assert.Equal(6, d.Kennwerte.Count);
        Assert.NotEmpty(d.Anpassung);
        Assert.Null(d.Meldung);
        Assert.True(d.Vorhanden);
    }

    [Fact]
    public void Ohne_Querprofil_Schaetzung_nach_Strickler_sonst_keine()
    {
        var (abfluss, pegel) = Reihe(v => 0.5 * Math.Pow(v, 0.4));
        Laengspunkt[] laengs = [new(9_000, 30, 495), new(10_000, 30, 496), new(11_000, 32, 497)];
        var d = Fliessrechnung.Berechnen(new Kennlinienrohdaten("CH1", 10_000, abfluss, pegel, [], laengs));

        Assert.Equal(Kennliniendaten.Strickler, d.Quelle);
        Assert.Equal(0.4, d.M);
        Assert.Equal(Math.Round(Math.Pow(30 * Math.Sqrt(0.001), 0.6) / Math.Pow(30, 0.4), 5), d.A);
        Assert.Equal(30, d.Sohlenbreite);
        Assert.Equal(0.001, d.Gefaelle);
        Assert.Equal("strickler", d.Meldung);

        var keine = Fliessrechnung.Berechnen(new Kennlinienrohdaten("CH1", 10_000, abfluss, pegel, [], []));
        Assert.Equal(Kennliniendaten.Keine, keine.Quelle);
        Assert.Equal("kein_profil", keine.Meldung);
        Assert.False(keine.Vorhanden);

        var leer = Fliessrechnung.Berechnen(new Kennlinienrohdaten("CH1", 10_000, new Dictionary<DateTimeOffset, double>(), pegel, [], laengs));
        Assert.Equal("keine_stundenwerte", leer.Meldung);
    }

    [Fact]
    public void Drift_rechnet_Oberflaeche_Faktoren_und_Marge()
    {
        // v = 1 m/s: Oberfläche 1/0.85; tief 0.8, hoch 1.0 × 1.2 Marge
        var d = Fliessrechnung.Drift(1, 0.4, 1, Faktoren)!;
        Assert.Equal(Math.Round(0.8 / 0.85, 2), d.Tief);
        Assert.Equal(Math.Round(1.2 / 0.85, 2), d.Hoch);
        Assert.Equal(Math.Round(0.9 / 0.85, 2), d.Mitte);
        Assert.Null(Fliessrechnung.Drift(null, 0.4, 10, Faktoren));
        Assert.Null(Fliessrechnung.Drift(1, 0.4, 0, Faktoren));
    }

    [Fact]
    public void Uebersteuern_prueft_Bereich_und_Nachfuehren_behaelt_Handwerte()
    {
        var k = Kennlinie.Neu("2135", "Bern", "Aare", new Kennliniendaten(Kennliniendaten.Profil, 0.3, 0.35, "CH1", 1, 10, 500, 100, 0.9, [], [], [], null), Jetzt);
        Assert.False(k.Uebersteuern(0, 0.4, Jetzt).IstErfolg);
        Assert.Equal("kennlinie.ungueltig", k.Uebersteuern(1, 1.2, Jetzt).Fehler!.Code);

        Assert.True(k.Uebersteuern(0.4, 0.45, Jetzt).IstErfolg);
        k.Nachfuehren(new Kennliniendaten(Kennliniendaten.Profil, 0.31, 0.36, "CH1", 1, 10, 500, 100, 0.9, [], [], [], null), Jetzt.AddDays(1));
        Assert.Equal((Kennliniendaten.Manuell, 0.4, 0.45), (k.Daten.Quelle, k.Daten.A, k.Daten.M));

        k.Zuruecksetzen(new Kennliniendaten(Kennliniendaten.Profil, 0.31, 0.36, "CH1", 1, 10, 500, 100, 0.9, [], [], [], null), Jetzt.AddDays(1));
        Assert.Equal((Kennliniendaten.Profil, 0.31, false), (k.Daten.Quelle, k.Daten.A, k.Manuell));
        Assert.False(k.Veraltet(Jetzt.AddDays(1).AddHours(19)));
        Assert.True(k.Veraltet(Jetzt.AddDays(1).AddHours(20)));
    }

    [Fact]
    public void Verlauf_gleicht_Vorhersage_an_den_Messwert_an()
    {
        var bafu = new BafuVorhersage(Jetzt.AddHours(-1), [.. Enumerable.Range(0, 48).Select(h => new Abflusspunkt(Jetzt.AddHours(h), 100, 90, 120))]);
        var stunden = Enumerable.Range(1, 15).ToDictionary(h => Jetzt.AddHours(-h), _ => 110.0);
        var v = Abflussverlauf.Bilden(120, Jetzt, stunden, bafu);

        // 13 Stunden vorher, der Messwert und 96 Stunden Vorhersage (Vorhersage reicht 47 h, danach bis 2 h über das Ende)
        Assert.Equal(13, v.Reihe.Count(p => p.Zeit < Jetzt));
        Assert.Equal(120, v.Nach(0)!.Value.Abfluss);

        // Versatz 20 m³/s nimmt über 12 Stunden ab
        Assert.Equal(100 + (20 * (1 - (1 / 12.0))), v.Nach(1)!.Value.Abfluss, 1);
        Assert.Equal(100, v.Nach(12)!.Value.Abfluss);
        Assert.Equal((100d, 90d, 120d), v.Nach(24)!.Value);
        Assert.Equal(100, v.VorhersageMax);

        // ohne Vorhersage bleibt der Messwert
        var ohne = Abflussverlauf.Bilden(120, Jetzt, stunden, null);
        Assert.Equal(120, ohne.Nach(12)!.Value.Abfluss);
        Assert.Null(ohne.VorhersageAusgabe);
    }

    [Fact]
    public void Meldungen_bei_Abweichung_Abfluss_Gefahrenstufe_und_neuer_Vorhersage()
    {
        // Abfluss steigt in 2 h von 100 auf 200 m³/s
        var bafu = Vorhersage(Jetzt, h => h <= 2 ? 100 + (h * 50) : 200);
        var v = Abflussverlauf.Bilden(100, Jetzt, new Dictionary<DateTimeOffset, double>(), bafu);
        var z = new Fliesszustand();
        var eingestellt = Fliessrechnung.Drift(0.3, 0.4, 100, Faktoren)!.Mitte;

        var m = Fliessmeldungen.Pruefen("Aare – Bern", 0.3, 0.4, v, eingestellt, 2, [150, 180, 250, 300], Schwellen, z, Jetzt);
        Assert.Equal(["abweichung", "abfluss", "gefahrenstufe"], m.Select(x => x.Art));
        Assert.Contains("Gefahrenstufe 3 erwartet (jetzt 2)", m[2].Text, StringComparison.Ordinal);
        Assert.Contains("Aare – Bern: in 2 h", m[0].Text, StringComparison.Ordinal);

        // je Art höchstens einmal pro Stunde
        Assert.True(z.Annehmen(m[0]));
        Assert.False(z.Annehmen(m[0] with { Zeit = Jetzt.AddMinutes(30) }));
        Assert.True(z.Annehmen(m[0] with { Zeit = Jetzt.AddHours(1) }));

        // neue Vorhersage mit mindestens 20 % höherem Maximum
        var neuer = Abflussverlauf.Bilden(100, Jetzt, new Dictionary<DateTimeOffset, double>(), Vorhersage(Jetzt.AddHours(3), _ => 260));
        var m2 = Fliessmeldungen.Pruefen("Aare – Bern", 0.3, 0.4, neuer, null, null, null, Schwellen, z, Jetzt.AddHours(3));
        Assert.Contains(m2, x => x.Art == "vorhersage");

        // ohne Änderung keine Meldung
        var ruhig = Abflussverlauf.Bilden(100, Jetzt, new Dictionary<DateTimeOffset, double>(), Vorhersage(Jetzt.AddHours(6), _ => 100));
        Assert.Empty(Fliessmeldungen.Pruefen("x", 0.3, 0.4, ruhig, eingestellt, 1, [150], Schwellen with { NeueVorhersage = false }, new Fliesszustand(), Jetzt));
    }

    [Fact]
    public void Abweichung_unter_der_Mindestschwelle_wird_nicht_gemeldet()
    {
        var v = Abflussverlauf.Bilden(100, Jetzt, new Dictionary<DateTimeOffset, double>(), Vorhersage(Jetzt, _ => 104));
        var eingestellt = Fliessrechnung.Drift(0.3, 0.4, 100, Faktoren)!.Mitte;
        Assert.Null(Fliessmeldungen.Groesste(0.3, 0.4, v, eingestellt, Schwellen));
    }

    [Fact]
    public void Bafu_Vorhersage_lesen()
    {
        using var doc = JsonDocument.Parse("""
            {"plot":{"data":[
              {"name":"Gemessen","x":["2026-12-11T16:00:00.000+01:00","2026-12-12T16:00:00.000+01:00"],"y":[96.1,94.3]},
              {"name":"Median","x":["2026-12-12T16:00:00.000+01:00","2026-12-12T17:00:00.000+01:00"],"y":[94.3,93.9]},
              {"name":"Min. / Max.","x":["2026-12-12T17:00:00.000+01:00"],"y":[90]},
              {"name":"Min. / Max.","x":["2026-12-12T17:00:00.000+01:00"],"y":[99]}
            ]}}
            """);
        var v = Abflussvorhersage.Lesen(doc.RootElement)!;
        Assert.Equal(new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.Zero), v.Ausgabe);
        Assert.Equal(2, v.Werte.Count);
        Assert.Equal((93.9, 90d, 99d), (v.Werte[1].Abfluss, v.Werte[1].Tief, v.Werte[1].Hoch));

        using var leer = JsonDocument.Parse("""{"plot":{"data":[]}}""");
        Assert.Null(Abflussvorhersage.Lesen(leer.RootElement));
    }

    [Fact]
    public void Querprofile_nehmen_die_neuste_Vermessung_ohne_Lichtraumprofil()
    {
        using var doc = JsonDocument.Parse("""
            [
              {"gewissAddress":1010,"crossDistance":5,"height":501,"surveyDate":"2020-01-01T00:00:00Z","sectionName":"A","pointRole":"x"},
              {"gewissAddress":1010,"crossDistance":0,"height":505,"surveyDate":"2024-01-01T00:00:00Z","sectionName":"A","pointRole":"x"},
              {"gewissAddress":1010,"crossDistance":10,"height":500,"surveyDate":"2024-01-01T00:00:00Z","sectionName":"A","pointRole":"x"},
              {"gewissAddress":1010,"crossDistance":8,"height":510,"surveyDate":"2024-01-01T00:00:00Z","sectionName":"A","pointRole":"Lichtraumprofil"},
              {"gewissAddress":1200,"crossDistance":0,"height":506,"surveyDate":"2024-01-01T00:00:00Z","sectionName":"B","pointRole":"x"},
              {"gewissAddress":900,"crossDistance":0,"height":0,"surveyDate":"2024-01-01T00:00:00Z","sectionName":"C","pointRole":"x"}
            ]
            """);
        var p = Kennlinienrechner.Querprofile([.. doc.RootElement.EnumerateArray()], 1000);
        Assert.Equal([1010, 1200], p.Select(x => x.Gewiss));
        Assert.Equal((10, "2024-01-01"), (p[0].Abstand, p[0].Datum));
        Assert.Equal([0d, 10d], p[0].Punkte.Select(x => x[0]));
    }

    [Fact]
    public async Task Einsatz_ohne_Kennlinie_stoesst_Berechnung_an_und_meldet_dann()
    {
        var zeit = new FakeTimeProvider(Jetzt);
        var speicher = new SpeicherFake();
        var rechner = new RechnerFake();
        var einsatz = new EinsatzFake { Einsatz = EinsatzFake.Neu(["hydro", "flow", "flownote"]) };
        var leitung = Guid.CreateVersion7();
        einsatz.Kraefte.Add(Kraft(leitung, true));
        einsatz.Kraefte.Add(Kraft(Guid.CreateVersion7(), false));
        var orte = new OrteFake();
        orte.Orte.Add(new OrtDto(46.94, 7.45));
        var daten = Daten(100);
        var vorhersage = new VorhersageFake { Vorhersage = Vorhersage(Jetzt, h => h <= 2 ? 100 + (h * 50) : 200) };
        var lage = new LageFake { Geschwindigkeit = Fliessrechnung.Drift(0.3, 0.4, 100, Faktoren)!.Mitte };
        var f = new Fliessgeschwindigkeit(speicher, new QuelleFake(daten), rechner, vorhersage, einsatz, orte, lage, zeit);

        var r = await f.Handle(new EinsatzFliessAbfrage(leitung, einsatz.Einsatz.Id), Ct);
        Assert.Equal(("berechnung", "2135"), (r.Wert.Zustand, r.Wert.StationId));
        Assert.Equal(["2135"], rechner.Eingereiht);

        rechner.Ergebnisse["2135"] = new Kennliniendaten(Kennliniendaten.Profil, 0.3, 0.4, "CH1", 1000, 10, 500, 100, 0.9, [], [], [], null);
        r = await f.Handle(new EinsatzFliessAbfrage(leitung, einsatz.Einsatz.Id), Ct);
        Assert.Equal("bereit", r.Wert.Zustand);
        Assert.Equal([0, 3, 12, 24, 48], r.Wert.Kennzahlen.Select(k => k.Stunden));
        Assert.NotNull(r.Wert.Vorschlag);
        Assert.NotNull(r.Wert.Abweichung);
        Assert.Single(speicher.Kennlinien);

        // Meldungen ins Log und nur an die Einsatzleitung, einmal je Prüfung
        Assert.Contains(einsatz.Log, l => l.Art == "fliess_meldung" && l.Daten!["art"] == "abweichung");
        Assert.All(einsatz.Meldungen, m => Assert.Equal([leitung], m.Konten));
        var anzahl = einsatz.Meldungen.Count;
        zeit.Advance(TimeSpan.FromMinutes(2));
        await f.Handle(new EinsatzFliessAbfrage(leitung, einsatz.Einsatz.Id), Ct);
        Assert.Equal(anzahl, einsatz.Meldungen.Count);

        // Funktion «flow» aus: verboten
        einsatz.Einsatz = EinsatzFake.Neu(["hydro"]);
        Assert.Equal("funktion.aus", (await f.Handle(new EinsatzFliessAbfrage(leitung, einsatz.Einsatz.Id), Ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Verwaltung_uebersteuert_und_listet_Kennlinien()
    {
        var zeit = new FakeTimeProvider(Jetzt);
        var speicher = new SpeicherFake();
        var rechner = new RechnerFake();
        rechner.Ergebnisse["2135"] = new Kennliniendaten(Kennliniendaten.Profil, 0.3, 0.4, "CH1", 1000, 10, 500, 100, 0.9, [], [], [], null);
        var f = new Fliessgeschwindigkeit(speicher, new QuelleFake(Daten(100)), rechner, new VorhersageFake(), new EinsatzFake(), new OrteFake(), new LageFake(), zeit);

        var k = await f.Handle(new KennlinieUebersteuernBefehl("2135", new KennlinieAnfrage(0.5, 0.45)), Ct);
        Assert.Equal((Kennliniendaten.Manuell, 0.5, true), (k.Wert.Quelle, k.Wert.A, k.Wert.Manuell));
        Assert.Equal(Math.Round(0.5 * Math.Pow(100, 0.45), 2), k.Wert.Geschwindigkeit);

        Assert.Equal("kennlinie.ungueltig", (await f.Handle(new KennlinieUebersteuernBefehl("2135", new KennlinieAnfrage(-1, 0.4)), Ct)).Fehler!.Code);
        Assert.Equal("station.unbekannt", (await f.Handle(new KennlinieAbfrage("9999"), Ct)).Fehler!.Code);

        k = await f.Handle(new KennlinieUebersteuernBefehl("2135", new KennlinieAnfrage(null, null)), Ct);
        Assert.Equal((Kennliniendaten.Profil, 0.3, false), (k.Wert.Quelle, k.Wert.A, k.Wert.Manuell));

        var liste = await f.Handle(new KennlinienAbfrage(), Ct);
        Assert.Equal("2135", Assert.Single(liste.Wert).StationId);

        var geschwindigkeiten = await f.Handle(new StationsgeschwindigkeitenAbfrage(), Ct);
        Assert.Equal(Math.Round(0.3 * Math.Pow(100, 0.4), 2), Assert.Single(geschwindigkeiten.Wert).Geschwindigkeit);
    }

    [Fact]
    public async Task Einstellungen_pruefen_den_Bereich()
    {
        var speicher = new SpeicherFake();
        var f = new Fliessgeschwindigkeit(speicher, new QuelleFake(Daten(100)), new RechnerFake(), new VorhersageFake(), new EinsatzFake(), new OrteFake(), new LageFake(), new FakeTimeProvider(Jetzt));

        var e = (await f.Handle(new FliesseinstellungenAbfrage(), Ct)).Wert;
        Assert.Equal((0.8, 1.0, 20, 2), (e.DriftTief, e.DriftHoch, e.MargeProzent, e.HorizontH));

        Assert.Equal("umwelt.fliess", (await f.Handle(new FliesseinstellungenAendernBefehl(e with { DriftTief = 1.1, DriftHoch = 1.0 }), Ct)).Fehler!.Code);
        Assert.True((await f.Handle(new FliesseinstellungenAendernBefehl(e with { HorizontH = 6, Alle = true }), Ct)).IstErfolg);
        Assert.Equal((6, true), (speicher.Einstellungen.HorizontH, speicher.Einstellungen.FliessAlle));
    }

    [Fact]
    public void Nacht_gilt_von_1_bis_5_Uhr_Schweizer_Zeit()
    {
        Assert.True(Swiftwater.Umwelt.Infrastructure.KennlinienNacht.Nacht(new DateTimeOffset(2026, 12, 8, 1, 30, 0, TimeSpan.Zero)));
        Assert.False(Swiftwater.Umwelt.Infrastructure.KennlinienNacht.Nacht(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero)));
    }

    private static EinsatzkraftStandDto Kraft(Guid konto, bool leitung) =>
        new(konto, "Alex Muster", leitung, Guid.NewGuid(), null, false, null, null, null, false);

    private static Messdaten Daten(double abfluss) => new(
        new Dictionary<string, Station>
        {
            ["2135"] = new("2135", "Bern, Schönau", "Aare", false, 46.9339, 7.4497),
            ["2208"] = new("2208", "Thun", "Thunersee", true, 46.7560, 7.6200),
        },
        new Dictionary<string, Messwerte>
        {
            ["2135"] = new(abfluss, 502.12, null, 9.3, 2, null, Jetzt) { AbflussSchwellen = [150, 180, 250, 300] },
        },
        Jetzt,
        true);

    private static BafuVorhersage Vorhersage(DateTimeOffset ab, Func<int, double> q) =>
        new(ab, [.. Enumerable.Range(1, 48).Select(h => new Abflusspunkt(ab.AddHours(h), q(h), q(h) * 0.9, q(h) * 1.1))]);

    /// <summary>Stundenwerte über 300 Stunden mit Pegel passend zu v(Q) im Rechteckgerinne.</summary>
    private static (Dictionary<DateTimeOffset, double> Abfluss, Dictionary<DateTimeOffset, double> Pegel) Reihe(Func<double, double> v)
    {
        var abfluss = new Dictionary<DateTimeOffset, double>();
        var pegel = new Dictionary<DateTimeOffset, double>();
        for (var i = 0; i < 300; i++)
        {
            var t = Jetzt.AddHours(-300 + i);
            var q = 10 + (190.0 * i / 299);
            var flaeche = q / v(q);
            double unten = 500, oben = 505;
            for (var j = 0; j < 60; j++)
            {
                var mitte = (unten + oben) / 2;
                (unten, oben) = Fliessrechnung.Flaeche(Rechteck, mitte) < flaeche ? (mitte, oben) : (unten, mitte);
            }

            abfluss[t] = q;
            pegel[t] = (unten + oben) / 2;
        }

        return (abfluss, pegel);
    }

    private sealed class RechnerFake : IKennlinienrechner
    {
        public Dictionary<string, Kennliniendaten> Ergebnisse { get; } = [];

        public List<string> Eingereiht { get; } = [];

        public Task<Kennliniendaten> BerechnenAsync(Station station, CancellationToken ct) =>
            Task.FromResult(Ergebnisse.GetValueOrDefault(station.Id) ?? Kennliniendaten.Ohne("keine_vermessung"));

        public Kennliniendaten? Ergebnis(string stationId) => Ergebnisse.GetValueOrDefault(stationId);

        public void Einreihen(Station station) => Eingereiht.Add(station.Id);

        public Task<(string Gwl, int Gewiss)?> LagepunktAsync(string stationId, double breite, double laenge, double maxM, CancellationToken ct) =>
            Task.FromResult<(string, int)?>(("CH1", 1200));
    }

    private sealed class VorhersageFake : IAbflussvorhersage
    {
        public BafuVorhersage? Vorhersage { get; init; }

        public Task<(IReadOnlyDictionary<DateTimeOffset, double> Stunden, BafuVorhersage? Vorhersage)> AbrufenAsync(string stationId, CancellationToken ct) =>
            Task.FromResult<(IReadOnlyDictionary<DateTimeOffset, double>, BafuVorhersage?)>((new Dictionary<DateTimeOffset, double>(), Vorhersage));
    }

    private sealed class LageFake : ILagestand
    {
        public double? Geschwindigkeit { get; init; }

        public Task<LagestandDto> StandAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult(new LagestandDto(null, [], Geschwindigkeit, []));

        public Task<IReadOnlyList<FesterStandortKurzDto>> FesteStandorteAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<FesterStandortKurzDto>>([]);
    }
}

using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;

namespace Swiftwater.Umwelt.Tests;

/// <summary>Warnung bei steigendem Pegel oder Abfluss und Schwallbetriebe (PA-18 bis PA-20).</summary>
public sealed class PegelwarnungTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static readonly Warnschwellen Schwellen = new(20, 10, 30, true);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Dictionary<string, Station> Stationen() => new()
    {
        ["2135"] = new("2135", "Bern, Schönau", "Aare", false, 46.9339, 7.4497),
        ["2030"] = new("2030", "Thun", "Aare", false, 46.7579, 7.6181),
        ["2019"] = new("2019", "Brienzwiler", "Aare", false, 46.75, 8.09),
        ["2159"] = new("2159", "Belp", "Gürbe", false, 46.89, 7.50),
        ["2208"] = new("2208", "Thun", "Thunersee", true, 46.7560, 7.6200),
    };

    private static Messdaten Daten(DateTimeOffset zeit, double bern, double thun = 80, int? gs = 2, double? guerbePegel = 522.40) => new(
        Stationen(),
        new Dictionary<string, Messwerte>
        {
            ["2135"] = new(bern, 502.12, null, 9.3, gs, null, zeit),
            ["2030"] = new(thun, null, null, 8.1, null, null, zeit),
            ["2019"] = new(40, null, null, 7, null, null, zeit),
            ["2159"] = new(null, guerbePegel, null, null, null, null, zeit),
        },
        zeit,
        true);

    private static Pegelzustand Zustand(Messdaten d)
    {
        var z = new Pegelzustand();
        z.Aufnehmen("2135", "Aare, Bern, Schönau", false, Messpunkt.Aus(d.WerteVon("2135"), Jetzt));
        z.Aufnehmen("2159", "Gürbe, Belp", false, Messpunkt.Aus(d.WerteVon("2159"), Jetzt));
        return z;
    }

    [Fact]
    public void Anstieg_des_Abflusses_im_Zeitfenster_warnt_einmal()
    {
        var z = Zustand(Daten(Jetzt, 100));

        Assert.Empty(z.Pruefen(Daten(Jetzt.AddMinutes(10), 115).Werte, Schwellen, Jetzt.AddMinutes(10)));
        var w = Assert.Single(z.Pruefen(Daten(Jetzt.AddMinutes(20), 121).Werte, Schwellen, Jetzt.AddMinutes(20)));
        Assert.Equal(("2135", "abfluss", 100d, 121d, false), (w.StationId, w.Art, w.Von, w.Bis, w.Flussaufwaerts));
        Assert.Equal(Jetzt, w.Seit);

        // Wiederholung erst bei einem erneuten Anstieg um die Schwelle seit der letzten Meldung
        Assert.Empty(z.Pruefen(Daten(Jetzt.AddMinutes(30), 140).Werte, Schwellen, Jetzt.AddMinutes(30)));
        Assert.Equal(146, Assert.Single(z.Pruefen(Daten(Jetzt.AddMinutes(40), 146).Werte, Schwellen, Jetzt.AddMinutes(40))).Bis);
        Assert.Equal(2, z.Warnungen.Count);
    }

    [Fact]
    public void Langsamer_Anstieg_ausserhalb_des_Zeitfensters_warnt_nicht()
    {
        var z = Zustand(Daten(Jetzt, 100));
        for (var i = 1; i <= 12; i++)
        {
            var t = Jetzt.AddMinutes(10 * i);
            Assert.Empty(z.Pruefen(Daten(t, 100 + (i * 3)).Werte, Schwellen, t));
        }
    }

    [Fact]
    public void Kleine_Baeche_brauchen_den_Mindestanstieg()
    {
        var z = new Pegelzustand();
        var d = Daten(Jetzt, 1);
        z.Aufnehmen("2135", "Aare, Bern, Schönau", false, Messpunkt.Aus(d.WerteVon("2135"), Jetzt));
        Assert.Empty(z.Pruefen(Daten(Jetzt.AddMinutes(10), 1.4).Werte, Schwellen, Jetzt.AddMinutes(10)));
        Assert.Single(z.Pruefen(Daten(Jetzt.AddMinutes(20), 1.6).Werte, Schwellen, Jetzt.AddMinutes(20)));
    }

    [Fact]
    public void Pegel_nur_ohne_Abfluss_und_hoehere_Gefahrenstufe()
    {
        var z = Zustand(Daten(Jetzt, 100));
        var neu = z.Pruefen(Daten(Jetzt.AddMinutes(10), 100, gs: 3, guerbePegel: 522.52).Werte, Schwellen, Jetzt.AddMinutes(10));

        Assert.Equal(["gefahrenstufe", "pegel"], neu.Select(w => w.Art).Order());
        var pegel = neu.Single(w => w.Art == "pegel");
        Assert.Equal("2159", pegel.StationId);
        Assert.Equal(0.12, pegel.Bis - pegel.Von, 3);
        Assert.Equal((2d, 3d), (neu.Single(w => w.Art == "gefahrenstufe").Von, neu.Single(w => w.Art == "gefahrenstufe").Bis));

        // Gefahrenstufe nur auf Wunsch
        var ohne = Zustand(Daten(Jetzt, 100));
        Assert.Empty(ohne.Pruefen(Daten(Jetzt.AddMinutes(10), 100, gs: 3).Werte, Schwellen with { Gefahrenstufe = false }, Jetzt.AddMinutes(10)));
    }

    [Fact]
    public void Stationen_flussaufwaerts_am_selben_Gewaesser_mit_kleinerem_Abfluss()
    {
        var d = Daten(Jetzt, 100);
        var pls = new List<(double, double)> { (46.95, 7.45) };

        Assert.Equal(["2030"], Pegelzustand.Flussaufwaerts(d, ["2135"], pls, 30).Select(s => s.Id));
        Assert.Equal(["2030", "2019"], Pegelzustand.Flussaufwaerts(d, ["2135"], pls, 60).Select(s => s.Id));
        Assert.Empty(Pegelzustand.Flussaufwaerts(d, ["2135"], pls, 0));
        Assert.DoesNotContain(Pegelzustand.Flussaufwaerts(d, ["2030"], pls, 60), s => s.Id == "2135");
    }

    [Fact]
    public void Zustand_uebersteht_JSON()
    {
        var z = Zustand(Daten(Jetzt, 100));
        z.Pruefen(Daten(Jetzt.AddMinutes(10), 130).Werte, Schwellen, Jetzt.AddMinutes(10));
        var o = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var kopie = JsonSerializer.Deserialize<Pegelzustand>(JsonSerializer.Serialize(z, o), o)!;

        Assert.Equal(JsonSerializer.Serialize(z, o), JsonSerializer.Serialize(kopie, o));
        Assert.Equal(130, Assert.Single(kopie.Warnungen).Bis);
    }

    [Fact]
    public void Einstellungen_der_Warnung_pruefen_Bereiche()
    {
        var e = Umwelteinstellungen.Neu();
        Assert.True(e.WarnungAendern(true, 25, 15, 60, 0, false).IstErfolg);
        Assert.Equal((25, 15, 60, 0, false), (e.AnstiegProzent, e.AnstiegCm, e.ZeitfensterMin, e.FlussaufwaertsKm, e.GefahrenstufeWarnen));
        Assert.Equal("umwelt.warnung", e.WarnungAendern(true, 4, 15, 60, 0, false).Fehler!.Code);
        Assert.Equal("umwelt.warnung", e.WarnungAendern(true, 20, 10, 121, 0, false).Fehler!.Code);
        Assert.Equal("umwelt.warnung", e.WarnungAendern(true, 20, 10, 30, 101, false).Fehler!.Code);
    }

    [Fact]
    public async Task Einsatz_warnt_Einsatzkraefte_und_nennt_Schwallbetriebe()
    {
        var speicher = new SpeicherFake();
        var einsatz = new EinsatzFake();
        var konto = Guid.NewGuid();
        einsatz.Kraefte.Add(new EinsatzkraftStandDto(konto, "Alex Muster", false, Guid.NewGuid(), null, false, null, null, null, false));
        var orte = new OrteFake();
        orte.Orte.Add(new OrtDto(46.95, 7.45));
        orte.Schwall.Add(new BenannterOrtDto(Guid.NewGuid(), "KW Mühleberg", 46.968, 7.268));
        orte.Schwall.Add(new BenannterOrtDto(Guid.NewGuid(), "KW Innertkirchen", 46.70, 8.23));
        var quelle = new WechselQuelle { Daten = Daten(Jetzt, 100) };
        var uhr = new FakeTimeProvider(Jetzt);
        var h = new Messstationen(speicher, quelle, einsatz, orte, uhr);
        var abfrage = new EinsatzMessstationenAbfrage(Guid.NewGuid(), einsatz.Einsatz.Id);

        var r = (await h.Handle(abfrage, Ct)).Wert;
        var u = r.Ueberwachung!;
        Assert.True(u.An);
        Assert.Empty(u.Warnungen);
        Assert.Equal(["2135", "2159", "2030"], u.Stationen.Select(s => s.Id));
        Assert.Equal([false, false, true], u.Stationen.Select(s => s.Flussaufwaerts));
        Assert.Equal("KW Mühleberg", Assert.Single(u.Schwallbetriebe).Name);
        Assert.Equal(["pa_beginn", "pa_beginn", "pa_schwall"], einsatz.Log.Select(l => l.Art));

        // Abfluss steigt, geprüft wird aber höchstens alle 5 Minuten
        quelle.Daten = Daten(Jetzt.AddMinutes(3), 125);
        uhr.Advance(TimeSpan.FromMinutes(3));
        Assert.Empty((await h.Handle(abfrage, Ct)).Wert.Ueberwachung!.Warnungen);

        uhr.Advance(TimeSpan.FromMinutes(3));
        quelle.Daten = Daten(Jetzt.AddMinutes(6), 125, thun: 100);
        u = (await h.Handle(abfrage, Ct)).Wert.Ueberwachung!;
        Assert.Equal(["2030", "2135"], u.Warnungen.Select(w => w.StationId).Order());
        Assert.Equal(2, einsatz.Log.Count(l => l.Art == "pa_warnung"));
        Assert.Single(einsatz.Log, l => l.Art == "pa_schwall");
        var log = einsatz.Log.First(l => l.Art == "pa_warnung" && l.Daten!["station"] == "Aare, Bern, Schönau").Daten!;
        Assert.Equal(("100.0 m³/s", "125.0 m³/s", "6", "0"), (log["von"], log["bis"], log["minuten"], log["flussaufwaerts"]));
        Assert.StartsWith("KW Mühleberg (", log["schwall"], StringComparison.Ordinal);

        Assert.Equal(2, einsatz.Meldungen.Count);
        var m = einsatz.Meldungen.First(x => x.Text.StartsWith("Aare, Bern", StringComparison.Ordinal));
        Assert.Equal([konto], m.Konten);
        Assert.Equal("Abfluss steigt", m.Titel);
        Assert.EndsWith("Quelle: BAFU.", m.Text, StringComparison.Ordinal);
        Assert.Contains("Schwallbetrieb im Umkreis: KW Mühleberg", m.Text, StringComparison.Ordinal);
        Assert.Contains("(flussaufwärts)", einsatz.Meldungen.Single(x => x != m).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Ausgeschaltete_Warnung_prueft_nicht()
    {
        var speicher = new SpeicherFake();
        var e = await speicher.EinstellungenAsync(Ct);
        e.WarnungAendern(false, 20, 10, 30, 30, true);
        var einsatz = new EinsatzFake();
        var orte = new OrteFake();
        orte.Orte.Add(new OrtDto(46.95, 7.45));
        var h = new Messstationen(speicher, new WechselQuelle { Daten = Daten(Jetzt, 100) }, einsatz, orte, new FakeTimeProvider(Jetzt));

        var u = (await h.Handle(new EinsatzMessstationenAbfrage(Guid.NewGuid(), einsatz.Einsatz.Id), Ct)).Wert.Ueberwachung!;

        Assert.False(u.An);
        Assert.Empty(speicher.Ueberwachungen);
        Assert.Empty(u.Stationen);
    }
}

internal sealed class WechselQuelle : IMessdatenQuelle
{
    public required Messdaten Daten { get; set; }

    public Task<Messdaten> AktuellAsync(CancellationToken ct) => Task.FromResult(Daten);

    public IReadOnlyList<QuellenstandDto> Stand() => [];
}

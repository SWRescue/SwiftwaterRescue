using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.SharedKernel;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Contracts;
using Swiftwater.Umwelt.Domain;
using Swiftwater.Umwelt.Infrastructure.Quellen;

namespace Swiftwater.Umwelt.Tests;

public sealed class UmweltTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Messdaten Daten() => new(
        new Dictionary<string, Station>
        {
            ["2135"] = new("2135", "Bern, Schönau", "Aare", false, 46.9339, 7.4497),
            ["2030"] = new("2030", "Thun", "Aare", false, 46.7579, 7.6181),
            ["2208"] = new("2208", "Thun", "Thunersee", true, 46.7560, 7.6200),
            ["9999"] = new("9999", "Ohne Werte", "Gürbe", false, 46.94, 7.45),
        },
        new Dictionary<string, Messwerte>
        {
            ["2135"] = new(120.5, 502.12, null, 9.3, 2, "hoch", Jetzt),
            ["2030"] = new(80, null, null, 8.1, null, null, Jetzt),
            ["2208"] = new(null, 557.8, null, 7, null, null, Jetzt),
        },
        Jetzt,
        true);

    [Fact]
    public void Naechste_Stationen_mit_Werten_im_Umkreis()
    {
        var n = Daten().Naechste([(46.95, 7.45)], 15, 3, false);
        Assert.Equal(["2135"], n.Select(x => x.Station.Id));

        var weit = Daten().Naechste([(46.95, 7.45), (46.76, 7.62)], 15, 3, true);
        Assert.Equal(3, weit.Count);
        Assert.DoesNotContain(weit, x => x.Station.Id == "9999");
    }

    [Fact]
    public void Werte_ergaenzen_ohne_zu_ueberschreiben()
    {
        var api = new Messwerte(100, null, null, null, null, null, Jetzt.AddMinutes(-10));
        var web = new Messwerte(99, 500, null, 8, 3, "hoch", Jetzt);
        var w = api.Ergaenzen(web);
        Assert.Equal(100, w.Abfluss);
        Assert.Equal(500, w.PegelMeereshoehe);
        Assert.Equal(3, w.Gefahrenstufe);
        Assert.Equal(Jetzt, w.Messzeit);
    }

    [Fact]
    public void Persoenliche_Stationen_hoechstens_20_und_gueltig()
    {
        var p = PersoenlicheStationen.Neu(Guid.NewGuid());
        Assert.True(p.Setzen(["2135", "2135", " 2030 "]).IstErfolg);
        Assert.Equal(["2135", "2030"], p.Stationen);
        Assert.Equal("umwelt.station", p.Setzen(["a b"]).Fehler!.Code);
        Assert.Equal("umwelt.zu_viele", p.Setzen(Enumerable.Range(1, 21).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture))).Fehler!.Code);
    }

    [Fact]
    public void Lv95_nach_Wgs84()
    {
        var (b, l) = Hydro.Lv95NachWgs84(2600000, 1200000);
        Assert.Equal(46.95108, b, 3);
        Assert.Equal(7.43863, l, 3);
    }

    [Fact]
    public void Schnittstelle_lesen()
    {
        using var orte = JsonDocument.Parse("""
            {"payload":{"2135":{"details":{"id":"2135","name":"Bern, Schönau","water-body-name":"Aare","water-body-type":"river","lat":46.9339,"lon":7.4497}},
            "x":{"details":{"id":"bad id!","lat":1,"lon":2}}}}
            """);
        var stationen = ExistenzQuelle.Stationen(orte.RootElement);
        Assert.Equal("Aare", Assert.Single(stationen).Value.Gewaesser);

        var ts = Jetzt.ToUnixTimeSeconds();
        using var werte = JsonDocument.Parse($$"""
            {"payload":[{"loc":"2135","par":"flow","val":120.5,"timestamp":{{ts}}},
            {"loc":"2135","par":"temperature","val":9.3,"timestamp":{{ts}}},
            {"loc":"2135","par":"flow_ls","val":5000,"timestamp":{{ts}}},
            {"loc":"2136","par":"flow_ls","val":5000,"timestamp":{{ts}}},
            {"loc":"2137","par":"flow","val":1,"timestamp":{{ts - 200000}}}]}
            """);
        var w = ExistenzQuelle.Werte(werte.RootElement, Jetzt)!;
        Assert.Equal(120.5, w["2135"].Abfluss);
        Assert.Equal(9.3, w["2135"].Temperatur);
        Assert.Equal(5, w["2136"].Abfluss);
        Assert.False(w.ContainsKey("2137"));
    }

    [Fact]
    public void Webseite_lesen_mit_Gefahrenstufe()
    {
        using var pq = JsonDocument.Parse("""
            {"meta":{"de":{"legend":{"level_4":"hoch"}}},"features":[
              {"geometry":{"coordinates":[2600000,1200000]},"properties":{"key":"2135","label":"Aare - Bern, Schönau","hydro_body_name":"Aare",
               "sensor_discharge_last_value":"120.5 m3/s","sensor_discharge_measured_at":"2026-12-08T11:50:00+01:00",
               "sensor_waterlevel_last_value":"502.12 m ü.M.","sensor_waterlevel_measured_at":"2026-12-08T11:50:00+01:00",
               "wl_1":"100 m3/s","wl_2":"150 m3/s","icon":"river_level_4"}},
              {"geometry":{"coordinates":[2600100,1200100]},"properties":{"key":"2999","label":"Defekt","failure_text":"Ausfall"}}]}
            """);
        var stationen = new Dictionary<string, Station>();
        var werte = new Dictionary<string, Messwerte>();
        Assert.True(HydrodatenQuelle.Lesen(pq.RootElement, false, Jetzt, stationen, werte));

        Assert.Equal("Bern, Schönau", stationen["2135"].Name);
        var w = werte["2135"];
        Assert.Equal(120.5, w.Abfluss);
        Assert.Equal(502.12, w.PegelMeereshoehe);
        Assert.Equal(2, w.Gefahrenstufe);
        Assert.Equal("hoch", w.Einordnung);
        Assert.True(stationen.ContainsKey("2999"));
        Assert.False(werte.ContainsKey("2999"));
    }

    [Fact]
    public async Task Einsatz_haelt_Werte_zu_Beginn_einmal_fest()
    {
        var speicher = new SpeicherFake();
        var einsatz = new EinsatzFake();
        var orte = new OrteFake();
        orte.Orte.Add(new OrtDto(46.95, 7.45));
        var h = new Messstationen(speicher, new QuelleFake(Daten()), einsatz, orte, new FakeTimeProvider(Jetzt));

        var r = (await h.Handle(new EinsatzMessstationenAbfrage(Guid.NewGuid(), einsatz.Einsatz.Id), Ct)).Wert;
        await h.Handle(new EinsatzMessstationenAbfrage(Guid.NewGuid(), einsatz.Einsatz.Id), Ct);

        Assert.Equal("2135", Assert.Single(r.Stationen).Id);
        Assert.Equal(Einsatzmessung.Beginn, Assert.Single(speicher.Messungen).Phase);
        var (art, daten) = Assert.Single(einsatz.Log);
        Assert.Equal("pa_beginn", art);
        Assert.Equal("Aare, Bern, Schönau", daten!["station"]);
        Assert.Equal("120.5 m³/s · 502.12 m ü. M. · 9.3 °C · GS 2", daten["werte"]);

        var ende = new UmweltEinsatzEnde(speicher, new QuelleFake(Daten()), einsatz, orte, new FakeTimeProvider(Jetzt));
        await ende.BeendetAsync(einsatz.Einsatz.Id, null, Ct);
        Assert.Equal("pa_ende", einsatz.Log.Last().Art);
    }

    [Fact]
    public async Task Einsatz_ohne_Funktion()
    {
        var einsatz = new EinsatzFake { Einsatz = EinsatzFake.Neu([]) };
        var h = new Messstationen(new SpeicherFake(), new QuelleFake(Daten()), einsatz, new OrteFake(), new FakeTimeProvider(Jetzt));
        var r = await h.Handle(new EinsatzMessstationenAbfrage(Guid.NewGuid(), einsatz.Einsatz.Id), Ct);
        Assert.Equal("funktion.aus", r.Fehler!.Code);
    }

    [Fact]
    public async Task Wassertemperatur_der_naechsten_Flussstation()
    {
        var t = await new Wassertemperatur(new QuelleFake(Daten())).NaechsteAsync([(46.76, 7.62)], 20, Ct);
        Assert.Equal(8.1, t.Grad);
        Assert.Equal("Aare, Thun", t.Station);

        var keine = await new Wassertemperatur(new QuelleFake(Daten())).NaechsteAsync([(46.0, 9.0)], 5, Ct);
        Assert.True(keine.Erreichbar);
        Assert.Null(keine.Grad);
    }
}

internal sealed class QuelleFake(Messdaten daten) : IMessdatenQuelle
{
    public Task<Messdaten> AktuellAsync(CancellationToken ct) => Task.FromResult(daten);

    public IReadOnlyList<QuellenstandDto> Stand() => [];
}

internal sealed class SpeicherFake : IUmweltSpeicher
{
    public Umwelteinstellungen Einstellungen { get; } = Umwelteinstellungen.Neu();

    public List<PersoenlicheStationen> Meine { get; } = [];

    public List<Einsatzmessung> Messungen { get; } = [];

    public Task<Umwelteinstellungen> EinstellungenAsync(CancellationToken ct) => Task.FromResult(Einstellungen);

    public Task<PersoenlicheStationen?> MeineAsync(Guid kontoId, bool erstellen, CancellationToken ct)
    {
        var m = Meine.FirstOrDefault(x => x.KontoId == kontoId);
        if (m is null && erstellen)
        {
            m = PersoenlicheStationen.Neu(kontoId);
            Meine.Add(m);
        }

        return Task.FromResult(m);
    }

    public Task<IReadOnlyList<Einsatzmessung>> MessungenAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Einsatzmessung>>([.. Messungen.Where(m => m.EinsatzId == einsatzId)]);

    public void Hinzufuegen(Einsatzmessung messung) => Messungen.Add(messung);

    public Task PersonLoeschenAsync(Guid kontoId, CancellationToken ct)
    {
        Meine.RemoveAll(m => m.KontoId == kontoId);
        return Task.CompletedTask;
    }

    public Unwettereinstellungen Unwetter { get; } = Unwettereinstellungen.Neu();

    public List<Unwettermeldung> Unwettermeldungen { get; } = [];

    public Task<Unwettereinstellungen> UnwettereinstellungenAsync(CancellationToken ct) => Task.FromResult(Unwetter);

    public Task<IReadOnlyList<Unwettermeldung>> UnwettermeldungenAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Unwettermeldung>>([.. Unwettermeldungen.Where(m => m.EinsatzId == einsatzId)]);

    public void Hinzufuegen(Unwettermeldung meldung) => Unwettermeldungen.Add(meldung);

    public List<Pegelueberwachung> Ueberwachungen { get; } = [];

    public Task<Pegelueberwachung?> PegelueberwachungAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Ueberwachungen.FirstOrDefault(u => u.EinsatzId == einsatzId));

    public void Hinzufuegen(Pegelueberwachung ueberwachung) => Ueberwachungen.Add(ueberwachung);

    public List<Kennlinie> Kennlinien { get; } = [];

    public Task<Kennlinie?> KennlinieAsync(string stationId, CancellationToken ct) =>
        Task.FromResult(Kennlinien.FirstOrDefault(k => k.StationId == stationId));

    public Task<IReadOnlyList<Kennlinie>> KennlinienAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Kennlinie>>([.. Kennlinien]);

    public void Hinzufuegen(Kennlinie kennlinie) => Kennlinien.Add(kennlinie);

    public List<Fliessueberwachung> Fliessueberwachungen { get; } = [];

    public Task<Fliessueberwachung?> FliessueberwachungAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Fliessueberwachungen.FirstOrDefault(u => u.EinsatzId == einsatzId));

    public void Hinzufuegen(Fliessueberwachung ueberwachung) => Fliessueberwachungen.Add(ueberwachung);

    public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;
}

internal sealed class EinsatzFake : IEinsatzZugriff
{
    public EinsatzZugriffDto Einsatz { get; set; } = Neu(["hydro"]);

    public List<(string Art, IReadOnlyDictionary<string, string>? Daten)> Log { get; } = [];

    public static EinsatzZugriffDto Neu(string[] funktionen) =>
        new(Guid.CreateVersion7(), Guid.CreateVersion7(), Jetzt(), true, true, true, funktionen, []);

    public Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) => Task.FromResult(Result.Erfolg(Einsatz));

    public Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct) =>
        Task.FromResult<Result<EinsatzZugriffDto>>(Fehler.NichtGefunden("oeffentlich.ungueltig", "Ungültig."));

    public Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
    {
        Log.Add((art, daten));
        return Task.CompletedTask;
    }

    public Task GeaendertAsync(Guid einsatzId, CancellationToken ct) => Task.CompletedTask;

    public List<EinsatzkraftStandDto> Kraefte { get; } = [];

    public List<(IReadOnlyCollection<Guid> Konten, string Titel, string Text)> Meldungen { get; } = [];

    public Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Result.Erfolg<IReadOnlyList<EinsatzkraftStandDto>>(Kraefte));

    public Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct)
    {
        Meldungen.Add((konten, titel, text));
        return Task.CompletedTask;
    }

    private static DateTimeOffset Jetzt() => new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);
}

internal sealed class OrteFake : IEinsatzorte
{
    public List<OrtDto> Orte { get; } = [];

    public Task<IReadOnlyList<OrtDto>> PlsAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<OrtDto>> LageorteAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<OrtDto>> FesteStandorteAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public List<BenannterOrtDto> Schwall { get; } = [];

    public Task<IReadOnlyList<BenannterOrtDto>> SchwallbetriebeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<BenannterOrtDto>>(Schwall);

    public Task<Swiftwater.SharedKernel.Result> SystemPlsAsync(Guid einsatzId, DateTimeOffset alarmzeit, double breite, double laenge, CancellationToken ct) =>
        Task.FromResult(Swiftwater.SharedKernel.Result.Erfolg());

    public Task<Swiftwater.SharedKernel.Result> UebungsPlsAsync(Guid einsatzId, Guid? rettlingId, int? rettlingNummer, double breite, double laenge, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct) =>
        Task.FromResult(Swiftwater.SharedKernel.Result.Erfolg());
}

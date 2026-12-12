using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Mittel.Domain;
using Swiftwater.Mittel.Infrastructure.Quellen;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Tests;

public sealed class HelikopterDomainTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 10, 0, 0, TimeSpan.Zero);

    private static Luftfahrzeug Lf(string hex = "4b1a01", string? ruf = null, string? reg = null, string? kat = null, double? hoehe = 500, int alterS = 5) =>
        new(hex, ruf, reg, null, null, kat, 47.0, 8.0, hoehe, false, 50, 90, 0, Jetzt.AddSeconds(-alterS));

    [Fact]
    public void Nahe_Orte_ergeben_einen_Kreis_weit_entfernte_je_einen()
    {
        var kreise = Zone.Kreise([(47.0, 8.0), (47.01, 8.01), (46.0, 7.0)], 15000);
        Assert.Equal(2, kreise.Count);
        Assert.True(kreise[0].RadiusM > 15000);
    }

    [Fact]
    public void Hoechstens_sechs_Abfragen()
    {
        var orte = Enumerable.Range(0, 10).Select(i => (45.0 + i, 8.0)).ToList();
        var kreise = Zone.Kreise(orte, 1000);
        Assert.Equal(Zone.MaxAbfragen, kreise.Count);
        Assert.All(orte, o => Assert.True(Zone.Enthaelt(kreise, o.Item1, o.Item2)));
    }

    [Fact]
    public void Rettungsliste_trifft_Rufzeichen_Kennzeichen_und_Adresse()
    {
        var rega = new Rettungskennung("RGA", "Rega");
        Assert.True(rega.Trifft(Lf(ruf: "RGA3  ")));
        Assert.False(rega.Trifft(Lf(ruf: "SWR12")));
        Assert.True(new Rettungskennung("HB-ZR", "Rega").Trifft(Lf(reg: "HBZRA")));
        Assert.True(new Rettungskennung("4B1A01", "X").Trifft(Lf()));
    }

    [Fact]
    public void Filter_Hoehe_und_Alter()
    {
        var e = Helikoptereinstellungen.Neu();
        Assert.True(e.Zeigen(Lf(kat: "A7"), Jetzt));
        Assert.False(e.Zeigen(Lf(kat: "A3"), Jetzt));
        Assert.True(e.Zeigen(Lf(ruf: "RGA1", kat: "A3"), Jetzt));
        Assert.False(e.Zeigen(Lf(kat: "A7", hoehe: 5000), Jetzt));
        Assert.False(e.Zeigen(Lf(kat: "A7", alterS: 120), Jetzt));
    }

    [Fact]
    public void Ungueltige_Einstellungen_werden_abgelehnt()
    {
        var e = Helikoptereinstellungen.Neu();
        var w = new Helikopterwerte(true, ["adsbfi"], "alle", "leitung", false, false, 15, 3000, 60, 5, 5, 0, [new("RGA", "Rega")], []);
        Assert.True(e.Aendern(w).IstErfolg);
        Assert.Equal("heli.quelle", e.Aendern(w with { Quellen = ["opensky"] }).Fehler!.Code);
        Assert.Equal("heli.bereich", e.Aendern(w with { UmkreisKm = 0 }).Fehler!.Code);
        Assert.Equal("heli.kennung", e.Aendern(w with { Rettungsliste = [new("r", "x")] }).Fehler!.Code);
        Assert.False(e.Sichtbar(true, false));
        Assert.True(e.Sichtbar(false, true));
    }

    [Fact]
    public void Antwort_von_adsb_fi_wird_nach_SI_gelesen()
    {
        using var doc = JsonDocument.Parse("""
            {"now":1796724000000,"ac":[
              {"hex":"~4b1a01","flight":"RGA3    ","r":"HB-ZRA","t":"EC45","category":"A7","lat":47.1,"lon":8.2,"alt_baro":1000,"gs":100,"track":45,"baro_rate":-500,"seen_pos":2},
              {"hex":"4b1a02","lat":47.2,"lon":8.3,"alt_baro":"ground"},
              {"hex":"4b1a03","alt_baro":500}
            ]}
            """);
        var liste = Adsbdienst.Lesen(doc.RootElement, Jetzt)!;
        Assert.Equal(2, liste.Count);
        var a = liste[0];
        Assert.Equal("4b1a01", a.Hex);
        Assert.Equal("RGA3", a.Rufzeichen);
        Assert.Equal(304.8, a.HoeheM);
        Assert.Equal(51.4, a.GeschwindigkeitMs);
        Assert.Equal(-2.54, a.SteigrateMs);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1796724000000).AddSeconds(-2), a.Gesehen);
        Assert.True(liste[1].AmBoden);
        Assert.Null(liste[1].HoeheM);
        Assert.Equal(10, Adsbdienst.Seemeilen(15000));
        Assert.Equal(250, Adsbdienst.Seemeilen(900000));
    }
}

public sealed class HelikopterHandlerTests
{
    private readonly FakeTimeProvider _zeit = new(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
    private readonly SpeicherFake _speicher = new();
    private readonly AdsbFake _quelle = new();
    private readonly EinsatzFake _einsaetze = new();
    private readonly OrteFake _orte = new();
    private readonly AufzeichnungFake _aufzeichnung = new();

    private Helikopter Handler() => new(_speicher, _quelle, _einsaetze, _orte, _aufzeichnung, _zeit);

    private EinsatzZugriffDto Einsatz(bool leitung = true, bool teilnehmend = true)
    {
        _einsaetze.Einsatz = new EinsatzZugriffDto(Guid.CreateVersion7(), Guid.CreateVersion7(), _zeit.GetUtcNow(), true, leitung, teilnehmend, [], []);
        return _einsaetze.Einsatz;
    }

    private void Einschalten(string sicht = "alle")
    {
        var r = _speicher.Einstellungen.Aendern(new Helikopterwerte(true, ["adsbfi", "adsblol"], "heli", sicht, false, false, 15, 3000, 60, 5, 5, 0, [new("RGA", "Rega")], []));
        Assert.True(r.IstErfolg);
    }

    [Fact]
    public async Task Ausgeschaltet_fragt_keine_Quelle()
    {
        var e = Einsatz();
        _orte.Orte.Add(new OrtDto(47, 8));
        var r = await Handler().Handle(new HelikopterAbfrage(Guid.NewGuid(), e.Id), TestContext.Current.CancellationToken);
        Assert.False(r.Wert.An);
        Assert.Equal(0, _quelle.Abfragen);
    }

    [Fact]
    public async Task Zeigt_gefilterte_Luftfahrzeuge_in_der_Zone()
    {
        Einschalten();
        var e = Einsatz();
        _orte.Orte.Add(new OrtDto(47, 8));
        var t = _zeit.GetUtcNow();
        _quelle.Liste.Add(new Luftfahrzeug("a", "RGA1", null, null, null, "A1", 47.01, 8.01, 300, false, null, null, null, t));
        _quelle.Liste.Add(new Luftfahrzeug("b", "SWR1", null, null, null, "A3", 47.01, 8.01, 300, false, null, null, null, t));
        _quelle.Liste.Add(new Luftfahrzeug("c", null, null, null, null, "A7", 48.5, 8.0, 300, false, null, null, null, t));
        var r = await Handler().Handle(new HelikopterAbfrage(Guid.NewGuid(), e.Id), TestContext.Current.CancellationToken);
        var lf = Assert.Single(r.Wert.Luftfahrzeuge);
        Assert.Equal("Rega", lf.Rettung);
        Assert.True(r.Wert.Schaltbar);
        Assert.Equal("Rega", Assert.Single(_aufzeichnung.Positionen).Name);
    }

    [Fact]
    public async Task Sichtbarkeit_nur_Leitung()
    {
        Einschalten("leitung");
        var e = Einsatz(leitung: false);
        _orte.Orte.Add(new OrtDto(47, 8));
        var r = await Handler().Handle(new HelikopterAbfrage(Guid.NewGuid(), e.Id), TestContext.Current.CancellationToken);
        Assert.False(r.Wert.Sichtbar);
        Assert.Equal(0, _quelle.Abfragen);
    }

    [Fact]
    public async Task Einsatzleitung_schaltet_aus_und_es_wird_geloggt()
    {
        Einschalten();
        var e = Einsatz();
        var ct = TestContext.Current.CancellationToken;
        Assert.True((await Handler().Handle(new HelikopterSchaltenBefehl(Guid.NewGuid(), e.Id, false), ct)).IstErfolg);
        Assert.Equal("heli_aus", Assert.Single(_einsaetze.Log).Art);
        Assert.False((await Handler().Handle(new HelikopterAbfrage(Guid.NewGuid(), e.Id), ct)).Wert.An);

        Einsatz(leitung: false);
        var r = await Handler().Handle(new HelikopterSchaltenBefehl(Guid.NewGuid(), _einsaetze.Einsatz!.Id, true), ct);
        Assert.Equal("heli.leitung", r.Fehler!.Code);
    }

    [Fact]
    public async Task Ohne_Einsatz_nur_mit_Umkreis_um_feste_Standorte()
    {
        Einschalten();
        _orte.Orte.Add(new OrtDto(47, 8));
        var ct = TestContext.Current.CancellationToken;
        Assert.False((await Handler().Handle(new HelikopterUmgebungAbfrage(), ct)).Wert.An);
        var d = _speicher.Einstellungen;
        d.Aendern(new Helikopterwerte(true, d.Quellen, d.Filter, d.Sichtbarkeit, false, false, 15, 3000, 60, 5, 5, 20, d.Rettungsliste, []));
        Assert.True((await Handler().Handle(new HelikopterUmgebungAbfrage(), ct)).Wert.An);
        Assert.Equal(1, _quelle.Abfragen);
    }
}

internal sealed class SpeicherFake : IMittelSpeicher
{
    public Helikoptereinstellungen Einstellungen { get; } = Helikoptereinstellungen.Neu();

    public List<EinsatzHelikopter> Schalter { get; } = [];

    public Task<Helikoptereinstellungen> EinstellungenAsync(CancellationToken ct) => Task.FromResult(Einstellungen);

    public Task<EinsatzHelikopter?> SchalterAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult(Schalter.FirstOrDefault(s => s.EinsatzId == einsatzId));

    public void Hinzufuegen(EinsatzHelikopter schalter) => Schalter.Add(schalter);

    public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;
}

internal sealed class AdsbFake : IAdsbQuelle
{
    public List<Luftfahrzeug> Liste { get; } = [];

    public int Abfragen { get; private set; }

    public Task<Adsbstand> AbfragenAsync(IReadOnlyList<Kreis> kreise, IReadOnlyList<string> quellen, int zwischenspeicherS, CancellationToken ct)
    {
        Abfragen++;
        return Task.FromResult(new Adsbstand([.. Liste], DateTimeOffset.UnixEpoch, true));
    }

    public IReadOnlyList<SpurpunktDto> Spur(string hex, DateTimeOffset seit) => [];

    public IReadOnlyList<AdsbQuellenstandDto> Stand() => [];
}

internal sealed class EinsatzFake : IEinsatzZugriff
{
    public EinsatzZugriffDto? Einsatz { get; set; }

    public List<(string Art, IReadOnlyDictionary<string, string>? Daten)> Log { get; } = [];

    public Task<Result<EinsatzZugriffDto>> LadenAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Einsatz?.Id == einsatzId ? Result.Erfolg(Einsatz) : (Result<EinsatzZugriffDto>)Fehler.NichtGefunden("einsatz.nicht_gefunden", "x"));

    public Task<Result<EinsatzZugriffDto>> OeffentlichAsync(string token, CancellationToken ct) =>
        Task.FromResult<Result<EinsatzZugriffDto>>(Fehler.NichtGefunden("oeffentlich.ungueltig", "Ungültig."));

    public Task LoggenAsync(Guid einsatzId, Guid? kontoId, string art, IReadOnlyDictionary<string, string>? daten, CancellationToken ct)
    {
        Log.Add((art, daten));
        return Task.CompletedTask;
    }

    public Task GeaendertAsync(Guid einsatzId, CancellationToken ct) => Task.CompletedTask;

    public Task<Result<IReadOnlyList<EinsatzkraftStandDto>>> EinsatzkraefteAsync(Guid akteur, Guid einsatzId, CancellationToken ct) =>
        Task.FromResult(Result.Erfolg<IReadOnlyList<EinsatzkraftStandDto>>([]));

    public Task MeldenAsync(IReadOnlyCollection<Guid> konten, Guid einsatzId, string art, string stufe, string titel, string text, CancellationToken ct) => Task.CompletedTask;
}

internal sealed class AufzeichnungFake : IAufzeichnungsspur
{
    public List<LuftfahrzeugPosition> Positionen { get; } = [];

    public Task LuftfahrzeugeAsync(Guid einsatzId, IReadOnlyList<LuftfahrzeugPosition> positionen, CancellationToken ct)
    {
        Positionen.AddRange(positionen);
        return Task.CompletedTask;
    }

    public List<FahrzeugPosition> Fahrzeuge { get; } = [];

    public Task FahrzeugeAsync(Guid einsatzId, IReadOnlyList<FahrzeugPosition> positionen, CancellationToken ct)
    {
        Fahrzeuge.AddRange(positionen);
        return Task.CompletedTask;
    }
}

internal sealed class OrteFake : IEinsatzorte
{
    public List<OrtDto> Orte { get; } = [];

    public Task<IReadOnlyList<OrtDto>> PlsAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<OrtDto>> LageorteAsync(Guid einsatzId, CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<OrtDto>> FesteStandorteAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<OrtDto>>(Orte);

    public Task<IReadOnlyList<BenannterOrtDto>> SchwallbetriebeAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<BenannterOrtDto>>([]);

    public Task<Swiftwater.SharedKernel.Result> SystemPlsAsync(Guid einsatzId, DateTimeOffset alarmzeit, double breite, double laenge, CancellationToken ct) =>
        Task.FromResult(Swiftwater.SharedKernel.Result.Erfolg());

    public Task<Swiftwater.SharedKernel.Result> UebungsPlsAsync(Guid einsatzId, Guid? rettlingId, int? rettlingNummer, double breite, double laenge, DateTimeOffset plsZeit, Guid? akteur, CancellationToken ct) =>
        Task.FromResult(Swiftwater.SharedKernel.Result.Erfolg());
}

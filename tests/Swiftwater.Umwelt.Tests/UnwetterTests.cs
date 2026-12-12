using System.Text.Json;
using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Lage.Contracts;
using Swiftwater.Umwelt.Application;
using Swiftwater.Umwelt.Domain;
using Swiftwater.Umwelt.Infrastructure.Quellen;

namespace Swiftwater.Umwelt.Tests;

public sealed class UnwetterTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    // Gebiet um Bern (46.9/7.4 bis 47.0/7.5) und ein zweites um Luzern
    private const string Feed = """
        {"warnings":[
          {"alert":{"identifier":"w1","status":"Actual","msgType":"Alert","info":[
            {"language":"de-CH","event":"Gewitter","headline":"Gewitterwarnung Stufe 3","description":"Starke Gewitter.","instruction":"Gewässer meiden.","severity":"Severe",
             "onset":"2026-12-08T11:00:00+00:00","expires":"2026-12-08T18:00:00+00:00",
             "parameter":[{"valueName":"awareness_level","value":"3; orange; Severe"},{"valueName":"awareness_type","value":"3; thunderstorm"}],
             "area":[{"areaDesc":"Bern","polygon":["46.9,7.4 46.9,7.5 47.0,7.5 47.0,7.4 46.9,7.4"]}]},
            {"language":"fr-CH","event":"Orages","headline":"Avis d'orages","description":"Orages forts.","instruction":"","severity":"Severe"}]}},
          {"alert":{"identifier":"w2","status":"Actual","msgType":"Alert","info":[
            {"language":"de","event":"Lawinen","headline":"x","description":"","instruction":"","severity":"Severe","expires":"2026-12-09T00:00:00+00:00",
             "parameter":[{"valueName":"awareness_level","value":"4; red; Extreme"},{"valueName":"awareness_type","value":"9; avalanches"}],
             "area":[{"areaDesc":"Luzern","polygon":["47.0,8.2 47.0,8.4 47.1,8.4 47.1,8.2 47.0,8.2"]}]}]}},
          {"alert":{"identifier":"w3","status":"Actual","msgType":"Alert","info":[
            {"language":"de","event":"Regen","severity":"Moderate","expires":"2026-12-08T10:00:00+00:00",
             "parameter":[{"valueName":"awareness_level","value":"2; yellow"},{"valueName":"awareness_type","value":"10; rain"}],
             "area":[{"areaDesc":"Bern","polygon":["46.9,7.4 46.9,7.5 47.0,7.5 47.0,7.4 46.9,7.4"]}]}]}},
          {"alert":{"identifier":"w4","status":"Test","msgType":"Alert","info":[{"language":"de"}]}},
          {"alert":{"identifier":"w5","status":"Actual","msgType":"Alert","info":[
            {"language":"de","event":"Wind","severity":"Minor",
             "parameter":[{"valueName":"awareness_level","value":"1; green"},{"valueName":"awareness_type","value":"1; wind"}],
             "area":[{"areaDesc":"Bern","polygon":["46.9,7.4 46.9,7.5 47.0,7.5 47.0,7.4 46.9,7.4"]}]}]}}
        ]}
        """;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Unwetterdaten Daten()
    {
        using var doc = JsonDocument.Parse(Feed);
        return Unwetterquelle.Lesen(doc.RootElement, Jetzt);
    }

    [Fact]
    public void Feed_lesen_filtert_Status_Stufe_1_und_abgelaufene()
    {
        var d = Daten();
        Assert.Equal(["w2", "w1"], d.Warnungen.Select(w => w.Id));
        var lawinen = d.Warnungen[0];
        Assert.Equal("lawinen", lawinen.Typ);
        Assert.Equal(4, lawinen.Stufe); // Schwere «Extreme» nur aus dem Feld severity
        var gewitter = d.Warnungen[1];
        Assert.Equal(3, gewitter.Stufe);
        Assert.Equal("Bern", gewitter.Gebiet);
        Assert.Equal(["de", "fr"], gewitter.Texte.Keys.Order());
        Assert.Equal("Gewässer meiden.", gewitter.Texte["de"].Anweisung);
        Assert.Equal(2, d.Gebiete.Count);
    }

    [Fact]
    public void Stufe_5_bei_Extreme_und_Stufe_1_entfaellt()
    {
        Assert.Equal(5, Unwetter.Stufe(4, "Extreme"));
        Assert.Equal(4, Unwetter.Stufe(4, "Severe"));
        Assert.Null(Unwetter.Stufe(1, "Minor"));
    }

    [Fact]
    public void Gefiltert_nach_Typen_und_Mindeststufe()
    {
        var e = Unwettereinstellungen.Neu();
        Assert.Equal(["w1"], Daten().Gefiltert(e, Jetzt).Select(w => w.Id)); // Lawinen standardmässig aus

        Assert.True(e.Aendern(["gewitter", "lawinen"], 4, true, true, 0).IstErfolg);
        Assert.Equal(["w2"], Daten().Gefiltert(e, Jetzt).Select(w => w.Id));
        Assert.Empty(Daten().Gefiltert(e, Jetzt.AddDays(2)));
    }

    [Fact]
    public void Einstellungen_pruefen()
    {
        var e = Unwettereinstellungen.Neu();
        Assert.False(e.Aendern(["sturm"], 2, true, true, 0).IstErfolg);
        Assert.False(e.Aendern([], 1, true, true, 0).IstErfolg);
        Assert.False(e.Aendern([], 2, true, true, 31).IstErfolg);
        Assert.True(e.Aendern(["wind", "gewitter"], 3, false, false, 30).IstErfolg);
        Assert.Equal(["gewitter", "wind"], e.Typen); // Reihenfolge des Katalogs
    }

    [Fact]
    public void Betroffen_innen_und_mit_Umkreis()
    {
        var d = Daten();
        var w = d.Warnungen;
        var innen = d.Betroffen(w, [new Punkt(46.95, 7.45)], [], 0);
        Assert.Equal(["w1"], innen.Select(x => x.Warnung.Id));
        Assert.True(innen[0].Pls);
        Assert.False(innen[0].Kraefte);

        // 46.95/7.52 liegt rund 1.5 km östlich des Gebiets
        Assert.Empty(d.Betroffen(w, [], [new Punkt(46.95, 7.52)], 0));
        var nah = d.Betroffen(w, [], [new Punkt(46.95, 7.52)], 5);
        Assert.True(Assert.Single(nah).Kraefte);
    }

    [Fact]
    public void Vereinfachen_behaelt_Form()
    {
        var ring = Enumerable.Range(0, 40).Select(i => new Punkt(47 + (0.0001 * i), 8)).Append(new Punkt(47.1, 8.1)).Append(new Punkt(47, 8)).ToList();
        var v = Unwetter.Vereinfachen(ring);
        Assert.True(v.Count < ring.Count);
        Assert.Equal(new Punkt(47, 8), v[0]);
        Assert.Equal(new Punkt(47, 8), v[^1]);
    }

    [Fact]
    public async Task Einsatz_meldet_neue_und_hoehere_Warnungen_einmal()
    {
        var speicher = new SpeicherFake();
        var einsatz = new EinsatzFake { Einsatz = EinsatzFake.Neu(["meteo"]) };
        var konto = Guid.CreateVersion7();
        einsatz.Kraefte.Add(new EinsatzkraftStandDto(konto, "A", false, Guid.Empty, null, true, null, null, null, false));
        var orte = new OrteFake();
        orte.Orte.Add(new OrtDto(46.95, 7.45));
        var quelle = new UnwetterQuelleFake(Daten());
        var zeit = new FakeTimeProvider(Jetzt);
        var h = new Unwetterwarnungen(speicher, quelle, einsatz, orte, zeit);

        var r = await h.Handle(new EinsatzUnwetterAbfrage(konto, einsatz.Einsatz.Id), Ct);
        Assert.True(r.IstErfolg);
        Assert.Equal("w1", Assert.Single(r.Wert.Betroffen).Id);
        var (art, daten) = Assert.Single(einsatz.Log);
        Assert.Equal("unwetter", art);
        Assert.StartsWith("Gewitter, Stufe 3 (erhebliche Gefahr), Gebiet Bern", daten!["warnung"], StringComparison.Ordinal);
        Assert.Equal([konto], Assert.Single(einsatz.Meldungen).Konten);

        // gleiche Warnung: nichts Neues
        zeit.Advance(TimeSpan.FromMinutes(2));
        await h.Handle(new EinsatzUnwetterAbfrage(konto, einsatz.Einsatz.Id), Ct);
        Assert.Single(einsatz.Log);

        // MeteoSchweiz ersetzt die Warnung durch eine höhere mit neuer Kennung
        var w = Daten().Warnungen.Single(x => x.Id == "w1") with { Id = "w1b", Stufe = 4 };
        quelle.Daten = Daten() with { Warnungen = [w] };
        zeit.Advance(TimeSpan.FromMinutes(2));
        await h.Handle(new EinsatzUnwetterAbfrage(konto, einsatz.Einsatz.Id), Ct);
        Assert.Equal(2, einsatz.Log.Count);
        Assert.Equal("unwetter_erhoeht", einsatz.Log[1].Art);
        Assert.Equal("3", einsatz.Log[1].Daten!["vorher"]);
    }

    [Fact]
    public async Task Ohne_Melden_nur_Log()
    {
        var speicher = new SpeicherFake();
        speicher.Unwetter.Aendern(Unwetter.StandardTypen, 2, true, false, 0);
        var einsatz = new EinsatzFake { Einsatz = EinsatzFake.Neu(["meteo"]) };
        var orte = new OrteFake();
        orte.Orte.Add(new OrtDto(46.95, 7.45));
        var h = new Unwetterwarnungen(speicher, new UnwetterQuelleFake(Daten()), einsatz, orte, new FakeTimeProvider(Jetzt));
        await h.Handle(new EinsatzUnwetterAbfrage(Guid.CreateVersion7(), einsatz.Einsatz.Id), Ct);
        Assert.Single(einsatz.Log);
        Assert.Empty(einsatz.Meldungen);
    }

    [Fact]
    public async Task Karte_ohne_Funktion_oder_ohne_Einsatz_gesperrt()
    {
        var speicher = new SpeicherFake();
        var einsatz = new EinsatzFake { Einsatz = EinsatzFake.Neu(["hydro"]) };
        var h = new Unwetterwarnungen(speicher, new UnwetterQuelleFake(Daten()), einsatz, new OrteFake(), new FakeTimeProvider(Jetzt));

        var aus = await h.Handle(new UnwetterAbfrage(Guid.CreateVersion7(), einsatz.Einsatz.Id), Ct);
        Assert.Equal("funktion.aus", aus.Fehler!.Code);

        var ohne = await h.Handle(new UnwetterAbfrage(Guid.CreateVersion7(), null), Ct);
        Assert.True(ohne.IstErfolg);
        Assert.Equal("w1", Assert.Single(ohne.Wert.Warnungen).Id);
        Assert.Equal("Bern", Assert.Single(ohne.Wert.Gebiete).Name);

        speicher.Unwetter.Aendern(Unwetter.StandardTypen, 2, false, true, 0);
        var gesperrt = await h.Handle(new UnwetterAbfrage(Guid.CreateVersion7(), null), Ct);
        Assert.Equal("unwetter.ohne_einsatz", gesperrt.Fehler!.Code);
    }

    [Fact]
    public async Task Quelle_ohne_Antwort_behaelt_keine_erfundenen_Daten()
    {
        var k = Microsoft.Extensions.Options.Options.Create(new UmweltKonfiguration { UnwetterAdresse = "http://127.0.0.1:9/feed" });
        using var quelle = new Unwetterquelle(new HttpFabrikFake(), k, new FakeTimeProvider(Jetzt), Microsoft.Extensions.Logging.Abstractions.NullLogger<Unwetterquelle>.Instance);
        var d = await quelle.AktuellAsync(false, Ct);
        Assert.False(d.Erreichbar);
        Assert.Empty(d.Warnungen);
        Assert.NotNull(quelle.Versuch().Fehler);
    }

    private sealed class HttpFabrikFake : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new FehlerHandler());

        private sealed class FehlerHandler : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
                Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.ServiceUnavailable));
        }
    }
}

internal sealed class UnwetterQuelleFake(Unwetterdaten daten) : IUnwetterQuelle
{
    public Unwetterdaten Daten { get; set; } = daten;

    public Task<Unwetterdaten> AktuellAsync(bool frisch, CancellationToken ct) => Task.FromResult(Daten);

    public (DateTimeOffset? Versucht, int Millisekunden, string? Fehler) Versuch() => (null, 0, null);
}

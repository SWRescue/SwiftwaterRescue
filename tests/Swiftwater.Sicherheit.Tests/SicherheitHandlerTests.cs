using Microsoft.Extensions.Time.Testing;
using Swiftwater.Sicherheit.Application;
using Swiftwater.Sicherheit.Contracts;
using Swiftwater.Sicherheit.Domain;
using Swiftwater.Umwelt.Contracts;

namespace Swiftwater.Sicherheit.Tests;

public sealed class SicherheitHandlerTests
{
    private static readonly Guid Ich = Guid.NewGuid();
    private static readonly Guid Leiterin = Guid.NewGuid();
    private static readonly Guid Andere = Guid.NewGuid();

    private readonly SpeicherFake _speicher = new();
    private readonly EinsatzFake _einsatz = new();
    private readonly OrteFake _orte = new();
    private readonly TemperaturFake _temperatur = new();
    private readonly FakeTimeProvider _zeit = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SicherheitImEinsatz Handler => new(_speicher, _einsatz, _orte, _temperatur, _zeit);

    private Guid Einsatz(bool leitung = false, params string[] aus)
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu(leitung, true, aus);
        _einsatz.Kraft(Ich, "Ich", leitung, 46.95, 7.45, _zeit.GetUtcNow());
        _einsatz.Kraft(Leiterin, "Leiterin", true, 47.5, 8.5, _zeit.GetUtcNow());
        _einsatz.Kraft(Andere, "Andere", false, 47.5, 8.5, _zeit.GetUtcNow());
        return z.Id;
    }

    [Fact]
    public async Task Notruf_meldet_kritisch_an_Leitung_und_Nahe()
    {
        var id = Einsatz();

        Assert.True((await Handler.Handle(new NotrufAusloesenBefehl(Ich, id, new NotrufAnfrage(null, null)), Ct)).IstErfolg);

        var n = Assert.Single(_speicher.Notrufe);
        Assert.Equal(46.95, n.Breite);
        Assert.Equal("sos", _einsatz.Log.Single().Art);
        var m = Assert.Single(_einsatz.Meldungen);
        Assert.Equal("Kritisch", m.Stufe);
        Assert.Equal([Leiterin], m.Konten);

        // ein zweites Auslösen erzeugt keinen weiteren Notruf
        await Handler.Handle(new NotrufAusloesenBefehl(Ich, id, new NotrufAnfrage(null, null)), Ct);
        Assert.Single(_speicher.Notrufe);
    }

    [Fact]
    public async Task Notruf_nur_mit_Funktion()
    {
        var id = Einsatz(false, "sos");
        var r = await Handler.Handle(new NotrufAusloesenBefehl(Ich, id, new NotrufAnfrage(46.9, 7.4)), Ct);
        Assert.Equal("funktion.aus", r.Fehler!.Code);
    }

    [Fact]
    public async Task Notruf_beenden_nur_selbst_oder_Leitung()
    {
        var id = Einsatz();
        await Handler.Handle(new NotrufAusloesenBefehl(Andere, id, new NotrufAnfrage(46.9, 7.4)), Ct);
        var n = _speicher.Notrufe.Single();

        Assert.Equal("einsatz.keine_leitung", (await Handler.Handle(new NotrufBeendenBefehl(Ich, id, n.Id), Ct)).Fehler!.Code);
        Assert.True((await Handler.Handle(new NotrufQuittierenBefehl(Ich, id, n.Id), Ct)).IstErfolg);
        Assert.Equal(Ich, n.QuittiertVon);
        Assert.True((await Handler.Handle(new NotrufBeendenBefehl(Andere, id, n.Id), Ct)).IstErfolg);
        Assert.False(n.Laeuft);
        Assert.Contains(_einsatz.Log, l => l.Art == "sos_ende");
    }

    [Fact]
    public async Task Wasserzeit_mit_Kaelteschutz_und_Richtwert()
    {
        var id = Einsatz();
        _speicher.Einsaetze.Add(Einsatzsicherheit.Neu(id));
        _speicher.Einsaetze[0].GradSetzen(12, _zeit.GetUtcNow());

        Assert.True((await Handler.Handle(new WasserzeitStartenBefehl(Ich, id, new WasserzeitAnfrage(null, Wasserzeitvorgaben.Trocken)), Ct)).IstErfolg);

        var w = _speicher.Wasserzeiten.Single();
        Assert.Equal(60 * 60, w.RichtwertS);
        Assert.Equal(Wasserzeitvorgaben.Trocken, _speicher.Kaelteschutz.Single().Zuletzt);
        Assert.Equal("60", _einsatz.Log.Single().Daten!["minuten"]);

        _zeit.Advance(TimeSpan.FromMinutes(25));
        Assert.True((await Handler.Handle(new WasserzeitBeendenBefehl(Ich, id, new WasserzeitAnfrage(null, null)), Ct)).IstErfolg);
        Assert.False(w.Laeuft);
        Assert.Equal("25", _einsatz.Log.Last().Daten!["minuten"]);
    }

    [Fact]
    public async Task Wasserzeit_fuer_andere_nur_Leitung()
    {
        var id = Einsatz();
        var r = await Handler.Handle(new WasserzeitStartenBefehl(Ich, id, new WasserzeitAnfrage(Andere, null)), Ct);
        Assert.Equal("einsatz.keine_leitung", r.Fehler!.Code);

        var ungueltig = await Handler.Handle(new WasserzeitStartenBefehl(Ich, id, new WasserzeitAnfrage(null, "badehose")), Ct);
        Assert.Equal("sicherheit.kaelteschutz", ungueltig.Fehler!.Code);
    }

    [Fact]
    public async Task Stand_warnt_beim_Richtwert_und_holt_Temperatur()
    {
        var id = Einsatz();
        _temperatur.Ergebnis = new WassertemperaturErgebnis(true, 3, "Aare, Bern", _zeit.GetUtcNow());
        await Handler.Handle(new WasserzeitStartenBefehl(Ich, id, new WasserzeitAnfrage(null, Wasserzeitvorgaben.Nass)), Ct);

        var stand = (await Handler.Handle(new SicherheitsstandAbfrage(Ich, id), Ct)).Wert;
        Assert.Equal(3, stand.Temperatur!.Grad);
        Assert.Equal("station", stand.Temperatur.Quelle);

        _zeit.Advance(TimeSpan.FromMinutes(15));
        await Handler.Handle(new SicherheitsstandAbfrage(Ich, id), Ct);

        Assert.Contains(_einsatz.Log, l => l.Art == "wz_richtwert");
        var m = _einsatz.Meldungen.Single(x => x.Art == "wasserzeit");
        Assert.Contains(Ich, m.Konten);
        Assert.Contains(Leiterin, m.Konten);
    }

    [Fact]
    public async Task Totmann_fragt_bei_Stillstand_nach()
    {
        var id = Einsatz(false, "wtime");
        var option = Guid.NewGuid();
        var e = _speicher.Einstellungen;
        e.Aendern(e.Notruf, e.Wasserzeit, e.Totmann with { Optionen = [option] });
        _einsatz.Kraft(Ich, "Ich", false, 46.95, 7.45, _zeit.GetUtcNow(), option);

        await Handler.Handle(new SicherheitsstandAbfrage(Ich, id), Ct);
        Assert.Empty(_speicher.Totmann);

        // weiterhin Standortmeldungen, aber am selben Ort
        _zeit.Advance(TimeSpan.FromMinutes(6));
        _einsatz.Kraft(Ich, "Ich", false, 46.95, 7.45, _zeit.GetUtcNow(), option);
        var stand = (await Handler.Handle(new SicherheitsstandAbfrage(Ich, id), Ct)).Wert;

        var t = Assert.Single(stand.Totmann);
        Assert.Equal("stillstand", t.Art);
        Assert.True(stand.IchUeberwacht);
        Assert.True((await Handler.Handle(new TotmannAntwortBefehl(Ich, id, t.Id, new TotmannAntwortAnfrage("ok")), Ct)).IstErfolg);
        Assert.False(_speicher.Totmann.Single().Offen);
        Assert.Contains(_einsatz.Log, l => l.Art == "tm_ok");
    }

    [Fact]
    public async Task Totmann_meldet_verlorene_Person_an_Leitung()
    {
        var id = Einsatz(false, "wtime");
        var option = Guid.NewGuid();
        var e = _speicher.Einstellungen;
        e.Aendern(e.Notruf, e.Wasserzeit, e.Totmann with { Optionen = [option] });
        _einsatz.Kraft(Ich, "Ich", false, 46.95, 7.45, _zeit.GetUtcNow(), option);
        await Handler.Handle(new SicherheitsstandAbfrage(Ich, id), Ct);

        _zeit.Advance(TimeSpan.FromMinutes(6));
        var stand = (await Handler.Handle(new SicherheitsstandAbfrage(Ich, id), Ct)).Wert;

        Assert.Empty(stand.Totmann); // «verloren» sieht nur die Einsatzleitung
        Assert.Equal(Totmannart.Verloren, _speicher.Totmann.Single().Art);
        var m = _einsatz.Meldungen.Single(x => x.Art == "totmann");
        Assert.Equal([Leiterin], m.Konten);
    }
}

using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Lage.Application;
using Swiftwater.Lage.Contracts;
using Swiftwater.Lage.Domain;

namespace Swiftwater.Lage.Tests;

public sealed class LageHandlerTests
{
    private static readonly Guid Akteur = Guid.NewGuid();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private readonly SpeicherFake _speicher = new();
    private readonly EinsatzFake _einsatz = new();
    private readonly GeodatenFake _geodaten = new();
    private readonly FakeTimeProvider _zeit = new(new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero));

    private LageImEinsatz Lage => new(_speicher, _einsatz, new KarteFake(), _geodaten, _zeit);

    private Standorte Standorte => new(_speicher, _geodaten, _zeit);

    private OeffentlicheLage Oeffentlich => new(_speicher, _einsatz, Lage, _geodaten);

    [Fact]
    public async Task Oeffentliches_Lagebild_ohne_Personenbezug()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        _einsatz.Token = new string('a', 32);
        Assert.True((await Lage.Handle(new MarkierungSetzenBefehl(Akteur, z.Id, new MarkierungAnfrage(Lageform.Punkt, "Boot", "#ff0000", null, [[46.9, 7.4]])), Ct)).IstErfolg);

        Assert.Equal("oeffentlich.ungueltig", (await Oeffentlich.Handle(new OeffentlichesLagebildAbfrage(new string('b', 32)), Ct)).Fehler!.Code);
        var bild = (await Oeffentlich.Handle(new OeffentlichesLagebildAbfrage(_einsatz.Token), Ct)).Wert;
        Assert.Null(bild.Lagebild.Markierungen.Single().ErstelltVon);
        Assert.Null(bild.Lagebild.Absuche);
        Assert.Empty(bild.Sperren);
    }

    [Fact]
    public async Task Oeffentliches_Gewaessernetz_nur_am_Pls()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        _einsatz.Token = new string('a', 32);
        Assert.True((await Lage.Handle(new PlsSetzenBefehl(Akteur, z.Id, new PlsAnfrage(46.9, 7.4, null)), Ct)).IstErfolg);

        Assert.Equal("oeffentlich.kein_pls", (await Oeffentlich.Handle(new OeffentlichesGewaessernetzAbfrage(_einsatz.Token, 8000, 47.1, 8.2), Ct)).Fehler!.Code);
        Assert.True((await Oeffentlich.Handle(new OeffentlichesGewaessernetzAbfrage(_einsatz.Token, 99999, 46.9, 7.4), Ct)).IstErfolg);
        Assert.Equal(30000, _geodaten.Netzabfragen.Single().Radius);
    }

    [Fact]
    public async Task Pls_setzen_loggt_und_meldet()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();

        var r = await Lage.Handle(new PlsSetzenBefehl(Akteur, z.Id, new PlsAnfrage(46.9, 7.4, null)), Ct);

        Assert.True(r.IstErfolg);
        Assert.Equal(46.9, _speicher.Lagen.Single().PlsBreite);
        Assert.Equal("pls", _einsatz.Log.Single().Art);
        Assert.Equal(1, _einsatz.Geaendert);
        var bild = (await Lage.Handle(new LagebildAbfrage(Akteur, z.Id), Ct)).Wert;
        Assert.True(bild.Pls!.Alarmzeit);
        Assert.Equal(z.Alarmzeit, bild.Pls.Zeit);
    }

    [Fact]
    public async Task Pls_nur_mit_Leitung()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu(leitung: false);

        var r = await Lage.Handle(new PlsSetzenBefehl(Akteur, z.Id, new PlsAnfrage(46.9, 7.4, null)), Ct);

        Assert.Equal("einsatz.keine_leitung", r.Fehler!.Code);
        Assert.Empty(_speicher.Lagen);
    }

    [Fact]
    public async Task Fliessgeschwindigkeit_fuer_Teilnehmende()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu(leitung: false);

        Assert.True((await Lage.Handle(new FliessgeschwindigkeitBefehl(Akteur, z.Id, new FliessgeschwindigkeitAnfrage(1.234, " Station  Bern ")), Ct)).IstErfolg);
        Assert.Equal(1.23, _speicher.Lagen.Single().Fliessgeschwindigkeit);
        var (art, daten) = _einsatz.Log.Single();
        Assert.Equal("fliess_quelle", art);
        Assert.Equal("Station Bern", daten!["quelle"]);
    }

    [Fact]
    public async Task Markierungen_nur_mit_eingeschalteter_Funktion()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu(aus: "poi");

        var r = await Lage.Handle(new MarkierungSetzenBefehl(Akteur, z.Id, new MarkierungAnfrage(Lageform.Punkt, "x", null, null, [[46.9, 7.4]])), Ct);

        Assert.Equal("funktion.aus", r.Fehler!.Code);
        Assert.Empty((await Lage.Handle(new LagebildAbfrage(Akteur, z.Id), Ct)).Wert.Markierungen);
    }

    [Fact]
    public async Task Linie_loggt_Laenge_und_wird_entfernt()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();

        var m = (await Lage.Handle(new MarkierungSetzenBefehl(Akteur, z.Id, new MarkierungAnfrage(Lageform.Linie, "Suchlinie", "#00FF00", null, [[46.9, 7.4], [46.91, 7.4]])), Ct)).Wert;

        Assert.Equal("#00ff00", m.Farbe);
        Assert.Equal("linie", _einsatz.Log[0].Art);
        Assert.Equal("1.11", _einsatz.Log[0].Daten!["km"]);
        Assert.True((await Lage.Handle(new MarkierungEntfernenBefehl(Akteur, z.Id, m.Id), Ct)).IstErfolg);
        Assert.Equal("linie_entfernt", _einsatz.Log[1].Art);
        Assert.Empty((await Lage.Handle(new LagebildAbfrage(Akteur, z.Id), Ct)).Wert.Markierungen);
    }

    [Fact]
    public async Task Symbol_muss_eingeschaltet_sein()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        _speicher.Einstellungen.KarteAendern(new KarteAngaben(["swisstopo_sat"], [], "swisstopo_sat", [], "lv95", 10, ["sw"], [], false));
        var fremd = Kataloge.Symbole.First(s => s.Satz == "sz");

        var r = await Lage.Handle(new MarkierungSetzenBefehl(Akteur, z.Id, new MarkierungAnfrage(Lageform.Punkt, "x", null, fremd.Schluessel, [[46.9, 7.4]])), Ct);
        Assert.Equal("lage.symbol_nicht_waehlbar", r.Fehler!.Code);

        r = await Lage.Handle(new MarkierungSetzenBefehl(Akteur, z.Id, new MarkierungAnfrage(Lageform.Punkt, "x", null, null, [[46.9, 7.4]])), Ct);
        Assert.Equal("lage.symbol_fehlt", r.Fehler!.Code);
    }

    [Fact]
    public async Task Standortmeldungen_fuellen_das_Raster()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        var lage = Lage;

        await lage.StandortAsync(Meldung(z, 46.90001, 7.4, 10), Ct);
        await lage.StandortAsync(Meldung(z, 46.90002, 7.4, 10), Ct);
        await lage.StandortAsync(Meldung(z, 46.95, 7.4, 80), Ct);

        var zeile = Assert.Single(_speicher.Absuche);
        Assert.Equal("46.9000,7.4000", zeile.Schluessel);
        var dto = (await lage.Handle(new AbsucheAbfrage(Akteur, z.Id, null), Ct)).Wert;
        Assert.Single(dto.Punkte);
        Assert.Empty(dto.Abschnitte);
    }

    [Fact]
    public async Task Standortmeldung_ohne_Funktion_zaehlt_nicht()
    {
        var z = EinsatzFake.Neu(aus: "swept");

        await Lage.StandortAsync(Meldung(z, 46.9, 7.4, 5), Ct);

        Assert.Empty(_speicher.Absuche);
    }

    [Fact]
    public async Task Abschnitte_markieren_und_zuruecknehmen()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();

        Assert.True((await Lage.Handle(new AbschnitteBefehl(Akteur, z.Id, new AbschnitteAnfrage(["1:0", "1:1", "1:1", "x"], true, 1234)), Ct)).IstErfolg);
        Assert.Equal(2, _speicher.Absuche.Count);
        Assert.Equal("1230", _einsatz.Log.Single().Daten!["m"]);
        Assert.True((await Lage.Handle(new AbschnitteBefehl(Akteur, z.Id, new AbschnitteAnfrage(["1:0"], false, null)), Ct)).IstErfolg);
        Assert.Equal(2, _speicher.Absuche.Count);
        Assert.False(_speicher.Absuche.Single(a => a.Schluessel == "1:0").Abgesucht);
        Assert.Equal("abgesucht_zurueck", _einsatz.Log[1].Art);
    }

    [Fact]
    public async Task Abschnitte_ohne_gueltige_Schluessel()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        Assert.Equal("lage.keine_abschnitte",
            (await Lage.Handle(new AbschnitteBefehl(Akteur, z.Id, new AbschnitteAnfrage(["a"], true, null)), Ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Flusssperre_ausnehmen_braucht_bekannten_Standort()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        var s = (await Standorte.Handle(new StandortAnlegenBefehl(Anfrage("Wehr")), Ct)).Wert;

        Assert.Equal("lage.nicht_gefunden", (await Lage.Handle(new FlusssperrenBefehl(Akteur, z.Id, new FlusssperrenAnfrage(null, Guid.NewGuid(), true)), Ct)).Fehler!.Code);
        Assert.True((await Lage.Handle(new FlusssperrenBefehl(Akteur, z.Id, new FlusssperrenAnfrage(false, s.Id, true)), Ct)).IstErfolg);
        Assert.Equal(["sperren_aus", "sperre_aus"], _einsatz.Log.Select(l => l.Art));
        var bild = (await Lage.Handle(new LagebildAbfrage(Akteur, z.Id), Ct)).Wert;
        Assert.False(bild.Flusssperren!.An);
        Assert.Equal([s.Id], bild.Flusssperren.Aus);
    }

    [Fact]
    public async Task Rettling_Pls_nur_fuer_eigene_Rettlinge()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu(leitung: false);

        Assert.Equal("lage.nicht_gefunden",
            (await Lage.Handle(new RettlingPlsSetzenBefehl(Akteur, z.Id, Guid.NewGuid(), new PlsAnfrage(46.9, 7.4, null)), Ct)).Fehler!.Code);
        Assert.True((await Lage.Handle(new RettlingPlsSetzenBefehl(Akteur, z.Id, z.Rettlinge[0].Id, new PlsAnfrage(46.9, 7.4, null)), Ct)).IstErfolg);
        Assert.Single((await Lage.Handle(new LagebildAbfrage(Akteur, z.Id), Ct)).Wert.RettlingPls);
    }

    [Fact]
    public async Task Uebernehmen_nimmt_Vorgaben_der_Objektart()
    {
        var k = (await Standorte.Handle(new KategorieAnlegenBefehl(new StandortkategorieAnfrage("Wehre", true)), Ct)).Wert;
        _speicher.Einstellungen.ObjektartenAendern([new ObjektartVorgabe("weir", k.Id, [], "#123456", null, true, false)], ["weir", "bridge"]);
        var linie = new QuellstandDto("W5", "weir", "", "Aare", new Dictionary<string, string>(), 46.9, 7.4, [[46.9, 7.4], [46.9, 7.401]], true);

        var s = (await Standorte.Handle(new StandortUebernehmenBefehl(new UebernehmenAnfrage([linie], null)), Ct)).Wert;

        Assert.Equal("Wehr", s.Name);
        Assert.Equal(Lageform.Linie, s.Form);
        Assert.Equal(k.Id, s.KategorieId);
        Assert.Equal("#123456", s.Farbe);
        Assert.Equal("W", s.Kuerzel is null ? "W" : s.Kuerzel);
        Assert.Equal(Abgleichstatus.Aktuell, s.Quelle!.Status);
    }

    [Fact]
    public async Task Abgleich_zaehlt_Fehler_und_Aenderungen()
    {
        var q = new QuellstandDto("N1", "weir", "Wehr", null, new Dictionary<string, string>(), 46.95, 7.45, null, false);
        var s = (await Standorte.Handle(new StandortUebernehmenBefehl(new UebernehmenAnfrage([q], null)), Ct)).Wert;
        var q2 = q with { Ref = "N2", Breite = 47.55, Laenge = 8.55 };
        await Standorte.Handle(new StandortUebernehmenBefehl(new UebernehmenAnfrage([q2], null)), Ct);
        _zeit.Advance(TimeSpan.FromDays(2));
        _geodaten.Kacheln[(74, 469)] = new ObjektkachelDto(74, 469,
            [new ObjektDto("N1", "weir", "Wehr neu", null, new Dictionary<string, string>(), 46.95, 7.45, null, false)], "test", _zeit.GetUtcNow(), false);

        var r = (await Standorte.Handle(new StandorteAbgleichenBefehl(), Ct)).Wert;

        Assert.Equal(new AbgleichDto(1, 1, 0, 1), r);
        Assert.Equal(Quellenstatus.Geaendert, _speicher.Standorte.Single(x => x.Id == s.Id).QuelleStatus);
        var neu = (await Standorte.Handle(new StandortQuelleBefehl(s.Id, "uebernehmen"), Ct)).Wert;
        Assert.Equal("Wehr neu", neu.Name);
        Assert.Equal(Abgleichstatus.Aktuell, neu.Quelle!.Status);
    }

    [Fact]
    public async Task Kategorie_in_Gebrauch_nicht_loeschbar_und_verschiebbar()
    {
        var a = (await Standorte.Handle(new KategorieAnlegenBefehl(new StandortkategorieAnfrage("A", true)), Ct)).Wert;
        var b = (await Standorte.Handle(new KategorieAnlegenBefehl(new StandortkategorieAnfrage("B", true)), Ct)).Wert;
        await Standorte.Handle(new StandortAnlegenBefehl(Anfrage("S") with { KategorieId = a.Id }), Ct);

        Assert.Equal("lage.in_gebrauch", (await Standorte.Handle(new KategorieLoeschenBefehl(a.Id), Ct)).Fehler!.Code);
        await Standorte.Handle(new KategorieVerschiebenBefehl(b.Id, -1), Ct);
        var liste = (await Standorte.Handle(new FesteStandorteAbfrage(true), Ct)).Wert.Kategorien;
        Assert.Equal(["B", "A"], liste.Select(k => k.Name));
    }

    [Fact]
    public async Task Vorgabe_Schwallbetrieb_wird_einmal_angelegt()
    {
        Assert.Empty((await Standorte.Handle(new FesteStandorteAbfrage(false), Ct)).Wert.Eigenschaften);

        var e = Assert.Single((await Standorte.Handle(new FesteStandorteAbfrage(true), Ct)).Wert.Eigenschaften);
        Assert.Equal(("Schwallbetrieb (Kraftwerk)", "🌊", "Schwall"), (e.Name, e.Symbol, e.Wirkung.ToString()));

        await Standorte.Handle(new EigenschaftLoeschenBefehl(e.Id), Ct);
        Assert.Empty((await Standorte.Handle(new FesteStandorteAbfrage(true), Ct)).Wert.Eigenschaften);
    }

    [Fact]
    public async Task Karte_ohne_Verwaltung_zeigt_nur_aktive_ohne_Quelle()
    {
        await Standorte.Handle(new StandortAnlegenBefehl(Anfrage("aktiv")), Ct);
        await Standorte.Handle(new StandortAnlegenBefehl(Anfrage("inaktiv") with { Aktiv = false }), Ct);

        var karte = (await Standorte.Handle(new FesteStandorteAbfrage(false), Ct)).Wert;

        Assert.Equal("aktiv", Assert.Single(karte.Standorte).Name);
    }

    [Fact]
    public async Task Einstellungen_fuer_die_App_ohne_eigene_Karte()
    {
        var e = (await new Einstellungen(_speicher, new KarteFake(), _geodaten).Handle(new LageeinstellungenAbfrage(null), Ct)).Wert;

        Assert.DoesNotContain(e.Karten, k => k.Schluessel == Kataloge.EigeneKarte);
        Assert.Equal(Kataloge.StandardKarte, e.StandardKarte);
        Assert.Equal(["weir", "bridge"], e.ObjektartenImEinsatz);
        var mit = (await new Einstellungen(_speicher, new KarteFake("/karten/osm.pmtiles"), _geodaten).Handle(new LageverwaltungAbfrage(), Ct)).Wert;
        Assert.True(mit.Katalog.Single(k => k.Karte.Schluessel == Kataloge.EigeneKarte).Verfuegbar);
    }

    [Fact]
    public async Task Person_entfernt_anonymisiert()
    {
        var z = _einsatz.Einsatz = EinsatzFake.Neu();
        await Lage.Handle(new MarkierungSetzenBefehl(Akteur, z.Id, new MarkierungAnfrage(Lageform.Punkt, "x", null, null, [[46.9, 7.4]])), Ct);

        await new LagePersonEntfernt(_speicher).EntferntAsync(Akteur, true, Ct);

        Assert.Null(_speicher.Markierungen.Single().ErstelltVon);
    }

    private static FesterStandortAnfrage Anfrage(string name) =>
        new(name, null, null, null, Lageform.Punkt, [[46.9, 7.4]], true, null, null, null);

    private StandortMeldung Meldung(EinsatzZugriffDto z, double b, double l, double gen) =>
        new(z.Id, Akteur, z.Funktionen, b, l, gen, false, _zeit.GetUtcNow());
}

using Microsoft.Extensions.Time.Testing;
using Swiftwater.Geodaten.Application;
using Swiftwater.Geodaten.Contracts;
using Swiftwater.Geodaten.Domain;

namespace Swiftwater.Geodaten.Tests;

public sealed class GewaessernetzDienstTests
{
    private static readonly Guid Konto = Guid.NewGuid();
    private readonly SpeicherFake _speicher = new();
    private readonly OverpassFake _overpass = new();
    private readonly AnfragenFake _anfragen = new();
    private readonly FakeTimeProvider _zeit = new(new DateTimeOffset(2026, 12, 8, 10, 0, 0, TimeSpan.Zero));
    private readonly GewaessernetzDienst _dienst;

    public GewaessernetzDienstTests() => _dienst = new GewaessernetzDienst(_speicher, [], _overpass, _anfragen, new LogFake(), _zeit);

    private static Ausschnitt Bern => Ausschnitt.Umkreis(5000, 46.948, 7.4474).Wert;

    [Fact]
    public async Task Zweite_Abfrage_kommt_aus_dem_Zwischenspeicher()
    {
        var erste = (await _dienst.AbfragenAsync(Konto, Bern, CancellationToken.None)).Wert;
        var zweite = (await _dienst.AbfragenAsync(Konto, Bern, CancellationToken.None)).Wert;

        Assert.Equal(NetzStand.Neu, erste.Stand);
        Assert.Equal("overpass", erste.Quelle);
        Assert.Equal(NetzStand.Zwischenspeicher, zweite.Stand);
        Assert.Single(zweite.Wege);
        Assert.Equal(1, _overpass.Aufrufe);
        Assert.Contains(_speicher.Gezaehlt, x => x.Herkunft == Herkunft.Server && x.Ok);
    }

    [Fact]
    public async Task Ohne_Antwort_alte_Daten_und_sonst_Rueckfall_im_Geraet()
    {
        _overpass.Antwortet = false;

        var ausstehend = (await _dienst.AbfragenAsync(Konto, Bern, CancellationToken.None)).Wert;

        Assert.Equal(NetzStand.Ausstehend, ausstehend.Stand);
        Assert.Equal(Bern.OverpassAbfrage, ausstehend.Abfrage);
        Assert.Equal(Geodateneinstellungen.StandardServer, ausstehend.Server);

        await _dienst.MeldenAsync(Konto, Bern, [Wege.Weg(46.95, 7.44)], CancellationToken.None);
        _zeit.Advance(TimeSpan.FromHours(3));
        var alt = (await _dienst.AbfragenAsync(Konto, Bern, CancellationToken.None)).Wert;

        Assert.Equal(NetzStand.Veraltet, alt.Stand);
        Assert.Equal("geraet", alt.Quelle);
    }

    [Fact]
    public async Task Geraet_darf_nur_nach_offener_Abfrage_melden()
    {
        var ergebnis = await _dienst.MeldenAsync(Konto, Bern, [Wege.Weg(46.95, 7.44)], CancellationToken.None);

        Assert.Equal("geodaten.nicht_erwartet", ergebnis.Fehler!.Code);
        Assert.Empty(_speicher.Netze);
    }

    [Fact]
    public async Task Gewaesser_ausserhalb_des_Ausschnitts_wird_abgelehnt()
    {
        _overpass.Antwortet = false;
        await _dienst.AbfragenAsync(Konto, Bern, CancellationToken.None);

        var ergebnis = await _dienst.MeldenAsync(Konto, Bern, [Wege.Weg(47.5, 8.5)], CancellationToken.None);

        Assert.Equal("geodaten.netz_ausserhalb", ergebnis.Fehler!.Code);
    }

    [Fact]
    public async Task Ohne_eingeschaltete_Quelle_ein_Konflikt()
    {
        _speicher.Einstellungen.Aendern([], false, false, false, [], [], 120);

        var ergebnis = await _dienst.AbfragenAsync(Konto, Bern, CancellationToken.None);

        Assert.Equal("geodaten.keine_quelle", ergebnis.Fehler!.Code);
    }

    [Fact]
    public async Task Geraeteergebnisse_zaehlen_nur_fuer_hinterlegte_Server()
    {
        await _dienst.ErgebnisseAsync(
        [
            new GeraeteergebnisDto(Geodateneinstellungen.StandardServer[0], true, 800, null),
            new GeraeteergebnisDto("https://fremd.example/api", false, 10, "x"),
        ], CancellationToken.None);

        Assert.Equal([(Geodateneinstellungen.StandardServer[0], Herkunft.Geraet, true)], _speicher.Gezaehlt);
    }

    [Fact]
    public void Einstellungen_pruefen_Server_und_ergaenzen_die_Reihenfolge()
    {
        var e = Geodateneinstellungen.Standard();

        Assert.False(e.Aendern([], true, true, true, ["ftp://x"], [], 120).IstErfolg);
        Assert.True(e.Aendern([Quelle.Overpass], true, true, true, ["https://a.example/api", "https://b.example/api"], ["https://b.example/api", "https://c"], 30).IstErfolg);
        Assert.Equal([Quelle.Overpass, Quelle.PostGis, Quelle.PostGisApi], e.Reihenfolge);
        Assert.Equal(["https://a.example/api"], e.OverpassAktiv);
    }
}

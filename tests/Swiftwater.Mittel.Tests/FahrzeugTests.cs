using Microsoft.Extensions.Time.Testing;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Mittel.Application;
using Swiftwater.Mittel.Contracts;
using Swiftwater.Mittel.Domain;
using Swiftwater.SharedKernel;

namespace Swiftwater.Mittel.Tests;

public sealed class FahrzeugDomainTests
{
    private static readonly DateTimeOffset Jetzt = new(2026, 12, 12, 10, 0, 0, TimeSpan.Zero);

    private static (Fahrzeugart Zug, Fahrzeugart Anhaenger, Fahrzeugart Boot, Dictionary<Guid, Fahrzeugart> Arten) Arten()
    {
        var arten = Standardarten.Erstellen();
        return (arten[0], arten[1], arten[2], arten.ToDictionary(a => a.Id));
    }

    internal static Fahrzeug Fz(string name, Fahrzeugart art, int minor, int? gesamtMax = null) =>
        Fahrzeug.Neu(new Fahrzeugwerte(name, null, art.Id, null, null, null, 1, minor, null, 0, gesamtMax)).Wert;

    [Fact]
    public void Standardarten_Zug_nimmt_Anhaenger_nimmt_Boot()
    {
        var (zug, anh, boot, _) = Arten();
        Assert.Equal(anh.Id, Assert.Single(zug.Aufnahmen).ArtId);
        Assert.Equal(boot.Id, Assert.Single(anh.Aufnahmen).ArtId);
        Assert.True(boot.Wasserfahrzeug);
        Assert.False(anh.NimmtPersonen);
    }

    [Fact]
    public void Beacon_Uuid_wird_vereinheitlicht()
    {
        Assert.Equal("e2c56db5-dffb-48d2-b060-d0f5a71096e0", Beacon.Uuid("E2C56DB5DFFB48D2B060D0F5A71096E0"));
        Assert.Null(Beacon.Uuid("kein-beacon"));
        Assert.Null(Beacon.Uuid(null));
    }

    [Fact]
    public void Ungueltige_Fahrzeuge_werden_abgelehnt()
    {
        var (_, _, boot, _) = Arten();
        var w = new Fahrzeugwerte("Boot 1", null, boot.Id, "B1", "#00aa77", null, 1, 2, null, 0, null);
        Assert.True(Fahrzeug.Neu(w).IstErfolg);
        Assert.Equal("fz.name", Fahrzeug.Neu(w with { Name = " " }).Fehler!.Code);
        Assert.Equal("fz.farbe", Fahrzeug.Neu(w with { Farbe = "rot" }).Fehler!.Code);
        Assert.Equal("fz.uuid", Fahrzeug.Neu(w with { Uuid = "xyz" }).Fehler!.Code);
        Assert.Equal("fz.beacon", Fahrzeug.Neu(w with { Major = 70000 }).Fehler!.Code);
        Assert.Equal("fz.mac", Fahrzeug.Neu(w with { Mac = "zz" }).Fehler!.Code);
    }

    [Fact]
    public void Beacon_trifft_mit_Standard_oder_eigener_Uuid()
    {
        var (_, _, boot, _) = Arten();
        var f = Fz("Boot", boot, 7);
        var std = Guid.NewGuid().ToString("D");
        Assert.True(f.Trifft(std, std, 1, 7));
        Assert.False(f.Trifft(std, std, 1, 8));
        Assert.False(f.Trifft(std, Guid.NewGuid().ToString("D"), 1, 7));
    }

    [Fact]
    public void Aufnahme_beachtet_Art_Hoechstzahl_und_Zyklen()
    {
        var (zug, anh, boot, arten) = Arten();
        var z = Fz("Zug", zug, 1);
        var a = Fz("Anhänger", anh, 2);
        var b1 = Fz("Boot 1", boot, 3);
        var b2 = Fz("Boot 2", boot, 4);
        var alle = new List<Fahrzeug> { z, a, b1, b2 };
        Assert.True(Verbund.KannAufnehmen(z, a, arten, alle));
        Assert.False(Verbund.KannAufnehmen(z, b1, arten, alle));
        Assert.True(Verbund.KannAufnehmen(a, b1, arten, alle));
        b1.Verbinden(a.Id, true);
        Assert.False(Verbund.KannAufnehmen(a, b2, arten, alle));
        a.Verbinden(z.Id, true);
        Assert.Equal([z, a], Verbund.Kette(b1, alle));
        Assert.Same(z, Verbund.Spitze(b1, alle));
        Assert.False(Verbund.KannAufnehmen(b1, z, arten, alle));
    }

    [Fact]
    public void Automatik_verbindet_gemeinsam_gesehene_und_trennt_allein_gesehene()
    {
        var (_, anh, boot, arten) = Arten();
        var a = Fz("Anhänger", anh, 2);
        var b = Fz("Boot", boot, 3);
        var alle = new List<Fahrzeug> { a, b };
        a.Sichten(47.0, 8.0, null, null, Jetzt);
        b.Sichten(47.0, 8.0, null, null, Jetzt);

        var aenderungen = Verbund.Automatik([a, b], alle, arten, 47.0, 8.0, out var voll);
        Assert.Equal(a.Id, Assert.Single(aenderungen).TraegerId);
        Assert.Equal(a.Id, b.TraegerId);
        Assert.Empty(voll);

        // allein gesehen, aber nahe beim Anhänger: bleibt verbunden
        Assert.Empty(Verbund.Automatik([b], alle, arten, 47.0003, 8.0, out _));

        // allein und weit weg: getrennt
        var t = Assert.Single(Verbund.Automatik([b], alle, arten, 47.01, 8.0, out _));
        Assert.Null(t.TraegerId);
        Assert.Equal(a.Id, t.BisherigerTraegerId);
        Assert.Null(b.TraegerId);
    }

    [Fact]
    public void Automatik_meldet_volle_Traeger_und_respektiert_Trennung_von_Hand()
    {
        var (_, anh, boot, arten) = Arten();
        var a = Fz("Anhänger", anh, 2);
        var b1 = Fz("Boot 1", boot, 3);
        var b2 = Fz("Boot 2", boot, 4);
        var alle = new List<Fahrzeug> { a, b1, b2 };
        b1.Verbinden(a.Id, true);
        Verbund.Automatik([a, b1, b2], alle, arten, 47.0, 8.0, out var voll);
        Assert.Equal(a.Id, Assert.Single(voll));
        Assert.Null(b2.TraegerId);

        b1.Verbinden(null, true);
        b1.Sichten(47.0, 8.0, null, null, Jetzt);
        Assert.Empty(Verbund.Automatik([a, b1], alle, arten, 47.0, 8.0, out _));
        Assert.Single(Verbund.Automatik([a, b1], alle, arten, 47.01, 8.0, out _));
    }

    [Fact]
    public void Einstellungen_pruefen_Werte_und_Sicht()
    {
        var e = Fahrzeugeinstellungen.Neu();
        var w = new Fahrzeugeinstellungswerte(e.StandardUuid, [], "teilnehmende", "recht", false, 10, 30, false, 15, true, true, -70);
        Assert.True(e.Aendern(w).IstErfolg);
        Assert.False(e.SichtbarImEinsatz(false, false));
        Assert.True(e.SichtbarImEinsatz(true, false));
        Assert.True(e.Aendern(w with { SichtEinsatz = "leitung" }).IstErfolg);
        Assert.False(e.SichtbarImEinsatz(true, false));
        Assert.True(e.SichtbarOhneEinsatz(true));
        Assert.False(e.SichtbarOhneEinsatz(false));
        Assert.False(e.Aendern(w with { SichtEinsatz = "jeder" }).IstErfolg);
        Assert.False(e.Aendern(w with { WeitereUuids = ["nix"] }).IstErfolg);
    }

    [Fact]
    public void Mangel_beheben_und_wieder_oeffnen()
    {
        var m = Mangel.Neu(Guid.NewGuid(), "Ruder klemmt", true, Guid.NewGuid(), Jetzt).Wert;
        Assert.Equal("fz.mangel", Mangel.Neu(Guid.NewGuid(), " ", false, null, Jetzt).Fehler!.Code);
        Assert.True(m.Beheben("ersetzt", Guid.NewGuid(), Jetzt).IstErfolg);
        Assert.NotNull(m.Behoben);
        m.Oeffnen();
        Assert.Null(m.Behoben);
    }
}

public sealed class FahrzeugHandlerTests
{
    private static readonly Guid Konto = Guid.NewGuid();
    private readonly FakeTimeProvider _zeit = new(new DateTimeOffset(2026, 12, 12, 10, 0, 0, TimeSpan.Zero));
    private readonly FahrzeugSpeicherFake _speicher = new();
    private readonly EinsatzFake _einsaetze = new();
    private readonly AufzeichnungFake _aufzeichnung = new();
    private readonly BerechtigungenFake _rechte = new();
    private readonly LogFake _log = new();

    private Fahrzeuge Handler() => new(_speicher, _einsaetze, _aufzeichnung, _rechte, new MitgliederFake(Konto), _log, _zeit);

    private EinsatzZugriffDto Einsatz(bool teilnehmend = true, bool laeuft = true, params string[] funktionen) =>
        _einsaetze.Einsatz = new EinsatzZugriffDto(Guid.NewGuid(), Guid.NewGuid(), _zeit.GetUtcNow(), laeuft, false, teilnehmend, funktionen.Length == 0 ? ["veh", "vehp"] : funktionen, []);

    private (Fahrzeug Anhaenger, Fahrzeug Boot) Flotte()
    {
        var arten = _speicher.Arten;
        var a = FahrzeugDomainTests.Fz("Anhänger", arten.First(x => x.Name == "Anhänger"), 2);
        var b = FahrzeugDomainTests.Fz("Boot", arten.First(x => x.Name == "Boot"), 3);
        _speicher.Fahrzeuge.AddRange([a, b]);
        return (a, b);
    }

    private FahrzeugsichtungAnfrage Meldung(Guid? einsatz, double breite, params (int Minor, int Rssi)[] beacons) =>
        new(einsatz, breite, 8.0, 5, [.. beacons.Select(b => new BeaconsichtungDto(_speicher.Einstellungen.StandardUuid, 1, b.Minor, b.Rssi, 80))]);

    [Fact]
    public async Task Sichtung_im_Einsatz_loggt_einmal_verbindet_und_zeichnet_auf()
    {
        var ct = TestContext.Current.CancellationToken;
        var (a, b) = Flotte();
        var e = Einsatz();
        var r = await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(e.Id, 47.0, (2, -60), (3, -65))), ct);
        Assert.True(r.IstErfolg);
        Assert.Equal(2, r.Wert.Uebernommen.Count);
        Assert.Equal(a.Id, b.TraegerId);
        Assert.Equal(2, _einsaetze.Log.Count(l => l.Art == "fz_gesehen"));
        Assert.Contains(_einsaetze.Log, l => l.Art == "fz_verladen");
        Assert.Equal(2, _speicher.Sichtungen.Count);
        Assert.Equal(2, _aufzeichnung.Fahrzeuge.Count);

        // innerhalb des Abstands nur stärkere Meldungen
        _zeit.Advance(TimeSpan.FromSeconds(5));
        var r2 = await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(e.Id, 47.0, (2, -80))), ct);
        Assert.Empty(r2.Wert.Uebernommen);
        _zeit.Advance(TimeSpan.FromSeconds(60));
        var r3 = await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(e.Id, 47.0, (2, -80))), ct);
        Assert.Single(r3.Wert.Uebernommen);
        Assert.Equal(2, _einsaetze.Log.Count(l => l.Art == "fz_gesehen"));
    }

    [Fact]
    public async Task Sichtung_nur_fuer_Teilnehmende_und_ausserhalb_nur_wenn_erlaubt()
    {
        var ct = TestContext.Current.CancellationToken;
        Flotte();
        var e = Einsatz(teilnehmend: false);
        Assert.Equal("fz.teilnahme", (await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(e.Id, 47.0, (2, -60))), ct)).Fehler!.Code);
        Assert.Equal("fz.ausserhalb", (await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(null, 47.0, (2, -60))), ct)).Fehler!.Code);
        Assert.Equal("fz.sichtung", (await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(null, 95.0)), ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Person_im_Boot_wird_Insasse()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, b) = Flotte();
        var e = Einsatz();
        var r = await Handler().Handle(new FahrzeugsichtungBefehl(Konto, Meldung(e.Id, 47.0, (3, -50))), ct);
        Assert.Equal(b.Id, r.Wert.ImFahrzeug);
        Assert.Single(_speicher.Insassen);

        var lage = await Handler().Handle(new FahrzeugeImEinsatzAbfrage(Konto, e.Id), ct);
        Assert.True(lage.Wert.Sichtbar);
        Assert.Contains(Konto, lage.Wert.Fahrzeuge.Single(f => f.Id == b.Id).AnBord);
    }

    [Fact]
    public async Task Von_Hand_verladen_prueft_Platz_und_Recht()
    {
        var ct = TestContext.Current.CancellationToken;
        var (a, b) = Flotte();
        var b2 = FahrzeugDomainTests.Fz("Boot 2", _speicher.Arten.First(x => x.Name == "Boot"), 4);
        _speicher.Fahrzeuge.Add(b2);
        var e = Einsatz();
        Assert.True((await Handler().Handle(new FahrzeugVerbundBefehl(Konto, e.Id, b.Id, a.Id), ct)).IstErfolg);
        Assert.Equal(a.Id, b.TraegerId);
        Assert.True(b.VonHand);
        Assert.Equal("fz.voll", (await Handler().Handle(new FahrzeugVerbundBefehl(Konto, e.Id, b2.Id, a.Id), ct)).Fehler!.Code);
        Assert.Equal("fz.verbund", (await Handler().Handle(new FahrzeugVerbundBefehl(Konto, null, b2.Id, a.Id), ct)).Fehler!.Code);
        Assert.True((await Handler().Handle(new FahrzeugVerbundBefehl(Konto, e.Id, b.Id, null), ct)).IstErfolg);
        Assert.Contains(_einsaetze.Log, l => l.Art == "fz_abgeladen");
    }

    [Fact]
    public async Task Ohne_Einsatz_sichtbar_nur_mit_Recht()
    {
        var ct = TestContext.Current.CancellationToken;
        Flotte();
        Assert.False((await Handler().Handle(new FahrzeugeOhneEinsatzAbfrage(Konto), ct)).Wert.Sichtbar);
        _rechte.Rechte.Add(Rechte.FahrzeugeSehen);
        var r = await Handler().Handle(new FahrzeugeOhneEinsatzAbfrage(Konto), ct);
        Assert.True(r.Wert.Sichtbar);
        Assert.False(r.Wert.Verbindbar);
        Assert.Equal(2, r.Wert.Fahrzeuge.Count);
    }

    [Fact]
    public async Task Doppelter_Beacon_wird_abgelehnt_und_Art_mit_Fahrzeugen_nicht_geloescht()
    {
        var ct = TestContext.Current.CancellationToken;
        var (a, _) = Flotte();
        var boot = _speicher.Arten.First(x => x.Name == "Boot");
        var r = await Handler().Handle(new FahrzeugSpeichernBefehl(null, new FahrzeugAnfrage("Boot 3", null, boot.Id, null, null, null, 1, 3, null, 0, null)), ct);
        Assert.Equal("fz.beacon_doppelt", r.Fehler!.Code);
        Assert.Equal("fz.art_benutzt", (await Handler().Handle(new FahrzeugartLoeschenBefehl(Konto, a.ArtId), ct)).Fehler!.Code);
    }

    [Fact]
    public async Task Endgueltig_loeschen_entfernt_Art_mit_Fahrzeugen_und_Maengeln()
    {
        var ct = TestContext.Current.CancellationToken;
        var (a, _) = Flotte();
        await Handler().Handle(new MangelSpeichernBefehl(Konto, null, new FahrzeugmangelAnfrage(a.Id, "Leck", false)), ct);
        _rechte.Rechte.Add(Rechte.EndgueltigLoeschen);
        Assert.True((await Handler().Handle(new FahrzeugartLoeschenBefehl(Konto, a.ArtId), ct)).IstErfolg);
        Assert.DoesNotContain(_speicher.Fahrzeuge, f => f.Id == a.Id);
        Assert.DoesNotContain(_speicher.Arten, x => x.Id == a.ArtId);
        Assert.Empty(_speicher.Maengel);
        Assert.Contains("endgültig", Assert.Single(_log.Texte));
    }

    [Fact]
    public async Task Maengel_erfassen_beheben_und_zaehlen()
    {
        var ct = TestContext.Current.CancellationToken;
        var (_, b) = Flotte();
        var m = await Handler().Handle(new MangelSpeichernBefehl(Konto, null, new FahrzeugmangelAnfrage(b.Id, "Leck", true)), ct);
        Assert.Equal("Test Person", m.Wert.ErfasstVon);
        var v = await Handler().Handle(new FahrzeugverwaltungAbfrage(), ct);
        Assert.Equal(1, v.Wert.Fahrzeuge.Single(f => f.Id == b.Id).OffeneMaengel);
        Assert.True((await Handler().Handle(new MangelBehebenBefehl(Konto, m.Wert.Id, "geflickt"), ct)).IstErfolg);
        var liste = await Handler().Handle(new MaengellisteAbfrage(), ct);
        Assert.NotNull(Assert.Single(liste.Wert.Maengel).Behoben);

        Assert.True((await Handler().Handle(new FahrzeugBereitschaftBefehl(b.Id, "Motor defekt"), ct)).IstErfolg);
        Assert.Equal("Motor defekt", b.NichtEinsatzbereit);
    }

    [Fact]
    public async Task Beaconkonfiguration_liefert_Uuids_und_Fahrzeuge()
    {
        var ct = TestContext.Current.CancellationToken;
        Flotte();
        var k = await Handler().Handle(new BeaconkonfigurationAbfrage(), ct);
        Assert.Equal(_speicher.Einstellungen.StandardUuid, Assert.Single(k.Wert.Uuids));
        Assert.Equal(2, k.Wert.Fahrzeuge.Count);
    }
}

internal sealed class FahrzeugSpeicherFake : IFahrzeugSpeicher
{
    public Fahrzeugeinstellungen Einstellungen { get; } = Fahrzeugeinstellungen.Neu();

    public List<Fahrzeugart> Arten { get; } = [.. Standardarten.Erstellen()];

    public List<Fahrzeug> Fahrzeuge { get; } = [];

    public List<Mangel> Maengel { get; } = [];

    public List<Fahrzeugsichtung> Sichtungen { get; } = [];

    public List<Insasse> Insassen { get; } = [];

    public Task<Fahrzeugeinstellungen> FahrzeugeinstellungenAsync(CancellationToken ct) => Task.FromResult(Einstellungen);

    public Task<IReadOnlyList<Fahrzeugart>> ArtenAsync(CancellationToken ct) => Task.FromResult<IReadOnlyList<Fahrzeugart>>([.. Arten]);

    public Task<IReadOnlyList<Fahrzeug>> FahrzeugeAsync(bool geloeschte, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Fahrzeug>>([.. Fahrzeuge.Where(f => geloeschte || !f.Geloescht)]);

    public Task<IReadOnlyList<Mangel>> MaengelAsync(DateTimeOffset behobenSeit, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Mangel>>([.. Maengel.Where(m => m.Behoben is null || m.Behoben >= behobenSeit)]);

    public Task<Mangel?> MangelAsync(Guid id, CancellationToken ct) => Task.FromResult(Maengel.FirstOrDefault(m => m.Id == id));

    public Task<bool> ArtBenutztAsync(Guid artId, CancellationToken ct) => Task.FromResult(Fahrzeuge.Any(f => f.ArtId == artId));

    public Task<bool> GesichtetAsync(Guid einsatzId, Guid fahrzeugId, CancellationToken ct) =>
        Task.FromResult(Sichtungen.Any(s => s.EinsatzId == einsatzId && s.FahrzeugId == fahrzeugId));

    public Task<DateTimeOffset?> LetzteSichtungAsync(Guid einsatzId, Guid fahrzeugId, CancellationToken ct) =>
        Task.FromResult(Sichtungen.Where(s => s.EinsatzId == einsatzId && s.FahrzeugId == fahrzeugId).Max(s => (DateTimeOffset?)s.Zeit));

    public Task<IReadOnlyList<Insasse>> InsassenAsync(Guid einsatzId, CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<Insasse>>([.. Insassen.Where(i => i.EinsatzId == einsatzId)]);

    public void Hinzufuegen(Fahrzeugart art) => Arten.Add(art);

    public void Hinzufuegen(Fahrzeug fahrzeug) => Fahrzeuge.Add(fahrzeug);

    public void Hinzufuegen(Mangel mangel) => Maengel.Add(mangel);

    public void Hinzufuegen(Fahrzeugsichtung sichtung) => Sichtungen.Add(sichtung);

    public void Hinzufuegen(Insasse insasse) => Insassen.Add(insasse);

    public void Entfernen(Fahrzeugart art) => Arten.Remove(art);

    public void Entfernen(Fahrzeug fahrzeug) => Fahrzeuge.Remove(fahrzeug);

    public void Entfernen(Mangel mangel) => Maengel.Remove(mangel);

    public void Entfernen(Insasse insasse) => Insassen.Remove(insasse);

    public Task SpeichernAsync(CancellationToken ct) => Task.CompletedTask;
}

internal sealed class BerechtigungenFake : IBerechtigungen
{
    public HashSet<string> Rechte { get; } = [];

    public Task<Berechtigung> ImMandantAsync(Guid kontoId, CancellationToken ct) => Task.FromResult(new Berechtigung(true, false, false, Rechte));
}

internal sealed class MitgliederFake(Guid konto) : IMitgliederVerzeichnis
{
    public Task<IReadOnlyList<MitgliedKurz>> ImMandantAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<MitgliedKurz>>([new MitgliedKurz(konto, "Test Person", "test", MitgliedStatus.Aktiv)]);

    public Task<IReadOnlyList<Guid>> MandantenAsync(Guid kontoId, CancellationToken ct) => Task.FromResult<IReadOnlyList<Guid>>([]);
}

internal sealed class LogFake : IApplikationslog
{
    public List<string> Texte { get; } = [];

    public Task SchreibenAsync(Logstufe stufe, string bereich, string text, Guid? kontoId, CancellationToken ct)
    {
        Texte.Add(text);
        return Task.CompletedTask;
    }
}

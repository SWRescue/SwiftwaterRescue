using System.Net;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Identitaet.Contracts;
using Swiftwater.Migration;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 3: Übernahme zweier PHP-Datenbanken mit erfundenen Daten (ADR 0018).</summary>
public sealed class MigrationTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>, IDisposable
{
    private readonly string _ordner = Directory.CreateTempSubdirectory("swr-migration-").FullName;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public void Dispose() => Directory.Delete(_ordner, recursive: true);

    private List<Quelle> Quellen()
    {
        var a = Path.Combine(_ordner, "a.sqlite");
        var b = Path.Combine(_ordner, "b.sqlite");
        Beispieldaten.Schreiben(a, 0, DateTimeOffset.UtcNow);
        Beispieldaten.Schreiben(b, 1, DateTimeOffset.UtcNow);
        return [new("seeland", "SR Seeland", PhpDaten.Lesen(a)), new("aare", "SR Aare", PhpDaten.Lesen(b))];
    }

    [Fact]
    public async Task Uebernimmt_Organisationen_Konten_und_Einsatzkonfiguration()
    {
        var quellen = Quellen();
        var vorschlag = Zuordnung.Vorschlagen(quellen);
        Assert.Equal(2, vorschlag.Count);

        // Die Plattform-Administration bestätigt nur Lena; Tim bleibt in zwei Konten.
        var datei = Path.Combine(_ordner, "zuordnung.csv");
        Zuordnung.Schreiben(datei, [.. vorschlag.Select(p => p with { Bestaetigt = p.Grund == "anmeldename+name" })], quellen);
        var bestaetigt = Zuordnung.Lesen(datei);
        Assert.Single(bestaetigt, p => p.Bestaetigt);

        var bericht = await new Importeur(api.Services, TimeProvider.System).ImportierenAsync(quellen, bestaetigt, Ct);

        Assert.False(bericht.HatFehler, string.Join('\n', bericht.Hinweise));
        Assert.Equal(1, bericht.Anzahl("Konten", "zusammengeführt"));
        Assert.Equal(6, bericht.Anzahl("Konten", "einzeln"));
        Assert.Contains(bericht.Hinweise, h => h.Contains("altes_recht", StringComparison.Ordinal));
        Assert.Contains(bericht.Hinweise, h => h.Contains("gibts_nicht", StringComparison.Ordinal));

        // bcrypt aus PHP gilt, wird neu gehasht und gilt danach weiter.
        var lena = api.Mit(await _client.AnmeldenAsync("lena.muster", Beispieldaten.Passwort));
        api.Mit(await _client.AnmeldenAsync("lena.muster", Beispieldaten.Passwort));
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.AnmeldenRohAsync("lena.muster", "falsch")).StatusCode);
        var ich = await (await lena.HolenAsync("/api/konto/ich")).LesenAsync<IchDto>();
        Assert.Equal(2, ich.Organisationen.Count);

        // Tim: zwei getrennte Konten, Einstellungen übernommen.
        var tim = await (await api.Mit(await _client.AnmeldenAsync("tim.b", Beispieldaten.Passwort)).HolenAsync("/api/konto/ich")).LesenAsync<IchDto>();
        Assert.Single(tim.Organisationen);
        Assert.Equal("fr", tim.Sprache);

        var konfiguration = await (await lena.HolenAsync("/api/t/seeland/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var wasser = Assert.Single(konfiguration.Einsatztypen, t => t.Name == "Wasserrettung");
        Assert.Equal("Kritisch", wasser.Alarmstufe);
        Assert.Equal("siren_water", wasser.Ton);
        Assert.Equal(["voice"], wasser.FunktionenAus);
        Assert.Equal(2, wasser.GruppenVorauswahl.Count);
        var leitung = Assert.Single(konfiguration.Benutzerrollen, r => r.Name == "Einsatzleitung");
        Assert.Equal([leitung.Id], wasser.Startrollen);
        var verpflegung = Assert.Single(konfiguration.Einsatztypen, t => t.Name == "Verpflegung");
        Assert.Equal(("Sekundaer", "Keine", "Pflicht"), (verpflegung.Kategorie, verpflegung.Alarmstufe, verpflegung.Bezug));
        Assert.DoesNotContain(konfiguration.Einsatztypen, t => t.Name == "Alt");
        Assert.Equal("pager", konfiguration.Einstellungen.StandardTon);
        Assert.False(konfiguration.Einstellungen.NachrichtenOhneRolle);
        Assert.Equal(5, konfiguration.Einrueckoptionen.Count);
        Assert.Contains(konfiguration.Spezialrollen, r => r.Name == "Verpflegung" && r.Farbe == "#999999" && r.Kategorie == "Sekundaer");
        var vorlagen = await (await lena.HolenAsync("/api/t/seeland/vorlagen-externe")).LesenAsync<List<VorlageExterneDto>>();
        Assert.Contains(vorlagen, v => v.Name == "Polizei" && v.Kuerzel == "POL" && v.SpezialrolleId != null);

        // Ein zweiter Lauf legt nichts doppelt an.
        var nochmals = await new Importeur(api.Services, TimeProvider.System).ImportierenAsync(quellen, bestaetigt, Ct);
        Assert.True(nochmals.HatFehler);
    }
}

using System.Net;
using System.Net.Http.Headers;
using System.Text;
using Swiftwater.Dokumente.Contracts;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 8: Dokumentenablage, Externe und Fotos über die API mit SQL Server.</summary>
public sealed class DokumenteTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private static readonly ZugriffDto Alle = new(true, [], []);
    private static readonly ZugriffDto Niemand = new(false, [], []);
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private static async Task<Guid> EinsatzMitLeitungAsync(HttpClient admin)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Dokumente", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        return einsatz.Id;
    }

    private static Task<HttpResponseMessage> HochladenAsync(HttpClient client, string pfad, byte[] daten) =>
        client.PostAsync(new Uri(pfad, UriKind.Relative), new ByteArrayContent(daten) { Headers = { ContentType = new MediaTypeHeaderValue("application/octet-stream") } }, Ct);

    private static async Task<OrdnerDto> OrdnerAsync(HttpClient admin, string name, bool teilbar = false) =>
        await (await admin.SendenAsync($"{Org}/verwaltung/dokumente/ordner", new OrdnerAnfrage(null, name, Alle, Niemand, Alle, teilbar))).LesenAsync<OrdnerDto>();

    [Fact]
    public async Task Ablage_Datei_Version_Suche_Bestaetigung_Favorit()
    {
        var admin = await AdminAsync();
        var ordner = await OrdnerAsync(admin, "Merkblätter");

        var antwort = await HochladenAsync(admin, $"{Org}/dokumente/ordner/{ordner.Id}/dateien?name=notiz.txt", Encoding.UTF8.GetBytes("Wurfsack immer mit Messer tragen."));
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        var eintrag = await antwort.LesenAsync<EintragDto>();
        Assert.Equal("datei", eintrag.Art);
        Assert.Equal("notiz.txt", eintrag.Dateiname);

        // DO-07: aktive Inhalte und falsche Endungen werden abgewiesen.
        var html = await HochladenAsync(admin, $"{Org}/dokumente/ordner/{ordner.Id}/dateien?name=seite.html", Encoding.UTF8.GetBytes("<html><script></script>"));
        Assert.Equal("dokumente.dateityp", await html.CodeAsync());

        // DO-04: Volltext in der Datei.
        var treffer = await (await admin.HolenAsync($"{Org}/dokumente/suche?begriff=messer")).LesenAsync<List<SuchtrefferDto>>();
        Assert.Contains(treffer, t => t.EintragId == eintrag.Id && t.Seite == 1);

        // DO-02: neue Version; die Datei liefert die laufende Version mit sicheren Headern aus.
        var neu = await HochladenAsync(admin, $"{Org}/dokumente/eintraege/{eintrag.Id}/versionen?name=notiz.txt&wesentlich=true", Encoding.UTF8.GetBytes("Version zwei"));
        Assert.Equal(2, (await neu.LesenAsync<EintragDto>()).Version);
        var datei = await admin.HolenAsync($"{Org}/dokumente/eintraege/{eintrag.Id}/datei");
        Assert.Equal("Version zwei", await datei.Content.ReadAsStringAsync(Ct));
        Assert.Contains("sandbox", datei.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        var detail = await (await admin.HolenAsync($"{Org}/dokumente/eintraege/{eintrag.Id}")).LesenAsync<EintragDetailDto>();
        Assert.Equal(2, detail.Versionen.Count);

        // DO-05, DO-06: Seite mit Lesebestätigung.
        var seite = await (await admin.SendenAsync($"{Org}/dokumente/eintraege", new EintragAnfrage(ordner.Id, "seite", "Sicherheitsregeln", null, ["sicherheit"], null, true, null, null,
            "Nie allein ins Wasser.", null, false, new BestaetigungDto("alle", Niemand, 14, false), true))).LesenAsync<EintragDto>();
        Assert.True(seite.Pflichtig);
        Assert.False(seite.Bestaetigt);
        var bestaetigt = await (await admin.SendenAsync($"{Org}/dokumente/eintraege/{seite.Id}/bestaetigen", new { })).LesenAsync<EintragDto>();
        Assert.True(bestaetigt.Bestaetigt);

        // DO-09: Favorit und zuletzt geöffnet.
        Assert.Equal(HttpStatusCode.NoContent, (await admin.PutAsync(new Uri($"{Org}/dokumente/eintraege/{seite.Id}/favorit", UriKind.Relative), null, Ct)).StatusCode);
        var ablage = await (await admin.HolenAsync($"{Org}/dokumente")).LesenAsync<AblageDto>();
        Assert.Contains(ablage.Eintraege, e => e.Id == seite.Id && e.Favorit);
        Assert.Contains(eintrag.Id, ablage.Zuletzt);

        // DO-03: Nur leere Ordner lassen sich löschen.
        Assert.Equal("dokumente.ordner_nicht_leer", await (await admin.DeleteAsync(new Uri($"{Org}/verwaltung/dokumente/ordner/{ordner.Id}", UriKind.Relative), Ct)).CodeAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/dokumente/eintraege/{eintrag.Id}", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.HolenAsync($"{Org}/dokumente/eintraege/{eintrag.Id}")).StatusCode);
    }

    [Fact]
    public async Task Externe_sehen_freigegebenen_Eintrag_bis_zur_Ruecknahme()
    {
        var admin = await AdminAsync();
        var einsatz = await EinsatzMitLeitungAsync(admin);
        var intern = await OrdnerAsync(admin, "Intern");
        var teilbar = await OrdnerAsync(admin, "Für Externe", teilbar: true);
        var geheim = await (await admin.SendenAsync($"{Org}/dokumente/eintraege", new EintragAnfrage(intern.Id, "seite", "Intern", null, null, null, true, null, null, "Nur intern", null, false, null, false))).LesenAsync<EintragDto>();
        var plan = await (await admin.SendenAsync($"{Org}/dokumente/eintraege", new EintragAnfrage(teilbar.Id, "seite", "Zufahrt", null, null, null, true, null, null, "Zufahrt über die Brücke", null, false, null, false))).LesenAsync<EintragDto>();

        // DO-11: nur aus teilbaren Ordnern.
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.SendenAsync($"{Org}/einsaetze/{einsatz}/dokumente/extern", new ExternAnfrage(geheim.Id, null, null))).StatusCode);
        var neu = await (await admin.SendenAsync($"{Org}/einsaetze/{einsatz}/dokumente/extern", new ExternAnfrage(plan.Id, false, 5))).LesenAsync<ExternNeuDto>();

        var gast = api.CreateClient();
        var dok = await (await gast.HolenAsync($"{Org}/gast/dokumente/{neu.Token}")).LesenAsync<GastDokumentDto>();
        Assert.Equal("Zufahrt", dok.Titel);
        Assert.Equal("Zufahrt über die Brücke", dok.Inhalt);
        Assert.Equal(HttpStatusCode.NotFound, (await gast.HolenAsync($"{Org}/gast/dokumente/falsch")).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/einsaetze/{einsatz}/dokumente/extern/{neu.Freigabe.Id}", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await gast.HolenAsync($"{Org}/gast/dokumente/{neu.Token}")).StatusCode);
    }

    [Fact]
    public async Task Foto_ohne_Exif_mit_Standort()
    {
        var admin = await AdminAsync();
        var einsatz = await EinsatzMitLeitungAsync(admin);
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE1, 0x00, 0x06, (byte)'E', (byte)'x', 0, 0, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0xFF, 0xD9];

        var antwort = await admin.SendenAsync($"{Org}/einsaetze/{einsatz}/fotos", new FotoAnfrage(Convert.ToBase64String(jpeg), null, null, 46.95, 7.44, 5, 90, "Kleidungsstück am Ufer"));
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        var foto = await antwort.LesenAsync<FotoDto>();
        Assert.Equal(46.95, foto.Breite);
        Assert.True(foto.Aendern);

        var bild = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz}/fotos/{foto.Id}/bild")).Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0xFF, 0xD8, 0xFF, 0xDA, 0x00, 0x02, 0x11, 0xFF, 0xD9], bild);

        var kein = await admin.SendenAsync($"{Org}/einsaetze/{einsatz}/fotos", new FotoAnfrage(Convert.ToBase64String("kein bild"u8.ToArray()), null, null, null, null, null, null, null));
        Assert.Equal("fotos.kein_jpeg", await kein.CodeAsync());

        var alle = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz}/fotos")).LesenAsync<FotosDto>();
        Assert.Single(alle.Fotos);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/einsaetze/{einsatz}/fotos/{foto.Id}", UriKind.Relative), Ct)).StatusCode);
    }
}

using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Lage.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 5: Lage im Einsatz und feste Standorte über die API mit SQL Server (JSON-Spalten, eindeutige Schlüssel).</summary>
public sealed class LageTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    private static async Task<Guid> EinsatzMitLeitungAsync(HttpClient admin)
    {
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Lage", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        return einsatz.Id;
    }

    [Fact]
    public async Task Pls_Markierungen_Sperren_und_Absuche()
    {
        var admin = await AdminAsync();
        var id = await EinsatzMitLeitungAsync(admin);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/pls", new PlsAnfrage(46.95, 7.44, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/fliessgeschwindigkeit", new FliessgeschwindigkeitAnfrage(1.5, "Schätzung"))).StatusCode);
        var bereich = await (await admin.SendenAsync($"{Org}/einsaetze/{id}/markierungen",
            new MarkierungAnfrage(Lageform.Bereich, "Sektor 1", "#3366ff", null, [[46.95, 7.44], [46.95, 7.45], [46.96, 7.45]]))).LesenAsync<MarkierungDto>();
        var standort = await (await admin.SendenAsync($"{Org}/verwaltung/standorte",
            new FesterStandortAnfrage("Wehr Engehalde", null, "W", null, Lageform.Punkt, [[46.97, 7.45]], true, null, null, [new NavigationspunktDto(46.971, 7.451, "Zufahrt")]))).LesenAsync<FesterStandortDto>();
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/flusssperren", new FlusssperrenAnfrage(null, standort.Id, true))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/absuche", new AbschnitteAnfrage(["1:0", "1:1"], true, 200))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/absuche", new AbschnitteAnfrage(["1:1", "2:0"], true, null))).StatusCode);

        var bild = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/lagebild")).LesenAsync<LagebildDto>();
        Assert.Equal(46.95, bild.Pls!.Breite);
        Assert.Equal(1.5, bild.Fliessgeschwindigkeit);
        var m = Assert.Single(bild.Markierungen);
        Assert.Equal(3, m.Punkte.Count);
        Assert.Equal([standort.Id], bild.Flusssperren!.Aus);
        Assert.StartsWith("3:", bild.Absuche!.Stand, StringComparison.Ordinal);
        Assert.NotEmpty(bild.Einstellungen.Karten);

        var absuche = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/absuche")).LesenAsync<AbsucheDto>();
        Assert.Equal(3, absuche.Abschnitte.Count);

        var standorte = await (await admin.HolenAsync($"{Org}/lage/standorte")).LesenAsync<FesteStandorteDto>();
        Assert.Equal("Zufahrt", standorte.Standorte.Single(s => s.Id == standort.Id).Navigation.Single().Notiz);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/einsaetze/{id}/markierungen/{bereich.Id}", UriKind.Relative), Ct)).StatusCode);
        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "pls");
        Assert.Contains(log, l => l.Art == "bereich");
        Assert.Contains(log, l => l.Art == "bereich_entfernt");
        Assert.Contains(log, l => l.Art == "abgesucht");
    }

    [Fact]
    public async Task Lagebild_als_Pdf_mit_Logeintrag()
    {
        var admin = await AdminAsync();
        var id = await EinsatzMitLeitungAsync(admin);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{id}/pls", new PlsAnfrage(46.95, 7.44, null))).StatusCode);
        (await admin.SendenAsync($"{Org}/einsaetze/{id}/markierungen",
            new MarkierungAnfrage(Lageform.Punkt, "Zufahrt", "#3366ff", null, [[46.951, 7.441]]))).EnsureSuccessStatusCode();

        var antwort = await admin.SendenAsync($"{Org}/einsaetze/{id}/lagebild/pdf",
            new LagebildPdfAnfrage(true, "de", null, [[[46.95, 7.44], [46.94, 7.43]]]));
        antwort.EnsureSuccessStatusCode();
        Assert.Equal("application/pdf", antwort.Content.Headers.ContentType?.MediaType);
        var pdf = await antwort.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal("%PDF"u8.ToArray(), pdf[..4]);

        var falsch = await admin.SendenAsync($"{Org}/einsaetze/{id}/lagebild/pdf", new LagebildPdfAnfrage(false, "de", [47, 8, 46, 7], null));
        Assert.Equal(HttpStatusCode.BadRequest, falsch.StatusCode);

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "lagebild_anonym");
    }

    [Fact]
    public async Task Einstellungen_speichern_und_lesen()
    {
        var admin = await AdminAsync();
        var vorher = await (await admin.HolenAsync($"{Org}/verwaltung/lage")).LesenAsync<LageverwaltungDto>();
        var karte = vorher.Karte with { Karten = ["swisstopo", "osm"], StandardKarte = "osm", Koordinatensystem = "wgs84" };

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/lage/karte", karte)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/verwaltung/lage/funktionen", vorher.Funktionen with { Vergleichsgeschwindigkeiten = [5, 15] })).StatusCode);

        var app = await (await admin.HolenAsync($"{Org}/lage/einstellungen")).LesenAsync<LageeinstellungenDto>();
        Assert.Equal(["osm", "swisstopo"], app.Karten.Select(k => k.Schluessel).Order());
        Assert.Equal("osm", app.StandardKarte);
        Assert.Equal("wgs84", app.Koordinatensystem);
        Assert.Equal([5, 15], app.Vergleichsgeschwindigkeiten);

        var falsch = await admin.ErsetzenAsync($"{Org}/verwaltung/lage/karte", karte with { StandardKarte = "eox_s2" });
        Assert.Equal("lage.karte_standard", await falsch.CodeAsync());
    }
}

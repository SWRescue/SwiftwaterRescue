using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;
using Swiftwater.Konzepte.Contracts;
using Swiftwater.Lage.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 8: Einsatzkonzepte über die API mit SQL Server (JSON-Spalten, eindeutige Ladung je Einsatz).</summary>
public sealed class KonzepteTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    private async Task<HttpClient> AdminAsync() =>
        api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));

    [Fact]
    public async Task Konzept_anlegen_vorschlagen_laden_und_entfernen()
    {
        var admin = await AdminAsync();
        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz").Id;

        var konzept = await (await admin.SendenAsync($"{Org}/verwaltung/konzepte", new KonzeptAnfrage(
            "Reuss Bremgarten",
            "Wehr und Brücke",
            "bereich",
            [[47.35, 8.33], [47.36, 8.33], [47.36, 8.345], [47.35, 8.345]],
            null,
            null,
            null,
            0,
            null,
            null,
            [typ],
            [
                new KonzeptelementDto(Guid.Empty, "markierung", true, "Wehr", "#ff0000", null, [[47.355, 8.34]], null, null, false, [], [], null, null, null),
                new KonzeptelementDto(Guid.Empty, "extern", true, "Feuerwehr", null, null, [[47.356, 8.34]], null, null, false, [], [], null, "FW", null),
                new KonzeptelementDto(Guid.Empty, "nachricht", false, null, null, null, [], "Achtung Wehr", null, false, [], [], null, null, null),
            ]))).LesenAsync<KonzeptDto>();
        Assert.Equal(3, konzept.Daten.Elemente!.Count);
        Assert.Equal("konzepte.bereich", await (await admin.SendenAsync($"{Org}/verwaltung/konzepte", konzept.Daten with { Bereich = [[47, 8]] })).CodeAsync());

        var verwaltung = await (await admin.HolenAsync($"{Org}/verwaltung/konzepte")).LesenAsync<KonzepteVerwaltungDto>();
        Assert.Equal("vorschlagen", verwaltung.Typen.Single(t => t.EinsatztypId == typ).Verhalten);

        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ, "Person in der Reuss", null, null, null, true, null))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();
        var url = $"{Org}/einsaetze/{einsatz.Id}/konzepte";

        var stand = await (await admin.HolenAsync(url)).LesenAsync<EinsatzkonzepteDto>();
        Assert.Equal("passend", stand.Konzepte.Single(k => k.Id == konzept.Id).Zustand);

        Assert.Equal(HttpStatusCode.NoContent, (await admin.ErsetzenAsync($"{Org}/einsaetze/{einsatz.Id}/pls", new PlsAnfrage(47.355, 8.34, null))).StatusCode);
        stand = await (await admin.HolenAsync(url)).LesenAsync<EinsatzkonzepteDto>();
        Assert.Equal("vorschlag", stand.Konzepte.Single(k => k.Id == konzept.Id).Zustand);

        var elemente = konzept.Daten.Elemente.Where(e => e.Vorausgewaehlt).Select(e => e.Id).ToList();
        stand = await (await admin.SendenAsync($"{url}/{konzept.Id}/laden", new KonzeptLadenAnfrage(elemente))).LesenAsync<EinsatzkonzepteDto>();
        Assert.Equal(2, stand.Konzepte.Single(k => k.Id == konzept.Id).Geladen.Count);

        var bild = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/lagebild")).LesenAsync<LagebildDto>();
        var wehr = Assert.Single(bild.Markierungen, m => m.Name == "Wehr");
        Assert.Equal(konzept.Id, wehr.KonzeptId);

        // Ein geladenes Konzept lässt sich nur deaktivieren (der Administrator hat das Recht zum endgültigen Löschen).
        stand = await (await admin.SendenAsync($"{url}/{konzept.Id}/entfernen", new { })).LesenAsync<EinsatzkonzepteDto>();
        Assert.Equal("entfernt", stand.Konzepte.Single(k => k.Id == konzept.Id).Zustand);
        bild = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/lagebild")).LesenAsync<LagebildDto>();
        Assert.DoesNotContain(bild.Markierungen, m => m.KonzeptId == konzept.Id);

        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Contains(log, l => l.Art == "konzept_geladen");
        Assert.Contains(log, l => l.Art == "konzept_entfernt");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(new Uri($"{Org}/verwaltung/konzepte/{konzept.Id}", UriKind.Relative), TestContext.Current.CancellationToken)).StatusCode);
    }
}

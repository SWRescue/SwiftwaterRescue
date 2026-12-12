using System.Net;
using Swiftwater.Einsaetze.Contracts;
using Swiftwater.Einsatzkonfiguration.Contracts;

namespace Swiftwater.Api.IntegrationTests;

/// <summary>Etappe 11d: Einsatz auf der Lagekarte – «Suchgebiet erreicht» (EK-06) über die API mit SQL Server.</summary>
public sealed class LagekarteTests(SwiftwaterApi api) : IClassFixture<SwiftwaterApi>
{
    private const string Org = "/api/t/" + SwiftwaterApi.TestMandant;
    private readonly HttpClient _client = api.CreateClient();

    [Fact]
    public async Task Suchgebiet_erreicht_wird_einmal_geloggt()
    {
        var admin = api.Mit(await _client.AnmeldenAsync(SwiftwaterApi.Admin, SwiftwaterApi.AdminPasswort));
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.SendenAsync($"{Org}/suchgebiet-erreicht", new { })).StatusCode);

        var konfiguration = await (await admin.HolenAsync($"{Org}/einsatzkonfiguration")).LesenAsync<EinsatzkonfigurationDto>();
        var typ = konfiguration.Einsatztypen.Single(t => t.Name == "Einsatz");
        var einsatz = await (await admin.SendenAsync($"{Org}/einsaetze", new EinsatzStartenAnfrage(typ.Id, "Suchgebiet", null, null, null, true, null, false))).LesenAsync<EinsatzKurzDto>();
        var option = konfiguration.Einrueckoptionen.Single(o => o.Code == "coordinator").Id;
        (await admin.SendenAsync($"{Org}/einsaetze/{einsatz.Id}/annehmen", new AnnehmenAnfrage(option, true))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/suchgebiet-erreicht", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.SendenAsync($"{Org}/suchgebiet-erreicht", new { })).StatusCode);
        var log = await (await admin.HolenAsync($"{Org}/einsaetze/{einsatz.Id}/log")).LesenAsync<List<EinsatzlogDto>>();
        Assert.Single(log, l => l.Art == "suchgebiet");
    }
}
